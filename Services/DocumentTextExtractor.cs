using System.IO.Compression;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace ai.Services;

public sealed class DocumentTextExtractor
{
    public const long MaxFileBytes = 8 * 1024 * 1024;
    public const int MaxTextCharacters = 120_000;
    private const int MaxPdfPages = 200;
    private const long MaxDocxXmlBytes = 20 * 1024 * 1024;

    public async Task<string> ExtractAsync(Stream source, string fileName, CancellationToken cancellationToken)
    {
        var extension = Path.GetExtension(fileName).ToLowerInvariant();
        if (extension is not ".pdf" and not ".docx" and not ".txt")
            throw new DocumentExtractionException("Поддерживаются только файлы PDF, DOCX и TXT.");

        await using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        while (true)
        {
            var read = await source.ReadAsync(chunk, cancellationToken);
            if (read == 0) break;
            if (buffer.Length + read > MaxFileBytes)
                throw new DocumentExtractionException("Размер файла не должен превышать 8 МБ.");
            await buffer.WriteAsync(chunk.AsMemory(0, read), cancellationToken);
        }
        buffer.Position = 0;

        try
        {
            var text = extension switch
            {
                ".txt" => await ExtractTextFileAsync(buffer, cancellationToken),
                ".docx" => ExtractDocx(buffer, cancellationToken),
                ".pdf" => ExtractPdf(buffer, cancellationToken),
                _ => string.Empty
            };

            text = text.Replace("\0", string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(text))
                throw new DocumentExtractionException("В файле не найден текст. Если это PDF-скан, его нужно сначала распознать с помощью OCR.");
            if (text.Length > MaxTextCharacters)
                throw new DocumentExtractionException("В документе слишком много текста для первой версии. Ограничение — 120 000 символов.");
            return text;
        }
        catch (DocumentExtractionException)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            throw new DocumentExtractionException("Не удалось прочитать файл. Проверьте, что он не повреждён и соответствует своему расширению.", ex);
        }
    }

    private static async Task<string> ExtractTextFileAsync(Stream stream, CancellationToken cancellationToken)
    {
        using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true, leaveOpen: true);
        var text = await reader.ReadToEndAsync(cancellationToken);
        if (text.Contains('\0'))
            throw new DocumentExtractionException("TXT-файл должен содержать обычный текст.");
        return text;
    }

    private static string ExtractDocx(Stream stream, CancellationToken cancellationToken)
    {
        using var archive = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true);
        var entry = archive.GetEntry("word/document.xml");
        if (entry is null)
            throw new DocumentExtractionException("Файл не является документом DOCX.");
        if (entry.Length > MaxDocxXmlBytes)
            throw new DocumentExtractionException("Содержимое DOCX слишком большое для обработки.");

        using var xmlStream = entry.Open();
        using var xmlReader = XmlReader.Create(xmlStream, new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            MaxCharactersInDocument = MaxDocxXmlBytes
        });
        var document = XDocument.Load(xmlReader);
        XNamespace word = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
        var result = new StringBuilder();
        foreach (var paragraph in document.Descendants(word + "p"))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var line = string.Concat(paragraph.Descendants(word + "t").Select(node => node.Value));
            if (string.IsNullOrWhiteSpace(line)) continue;
            AppendBounded(result, line, "\n");
        }
        return result.ToString();
    }

    private static string ExtractPdf(Stream stream, CancellationToken cancellationToken)
    {
        Span<byte> signature = stackalloc byte[5];
        var read = stream.Read(signature);
        stream.Position = 0;
        if (read != 5 || !signature.SequenceEqual("%PDF-"u8))
            throw new DocumentExtractionException("Файл не является документом PDF.");

        using var document = PdfDocument.Open(stream);
        if (document.NumberOfPages is < 1 or > MaxPdfPages)
            throw new DocumentExtractionException("PDF должен содержать от 1 до 200 страниц.");

        var result = new StringBuilder();
        foreach (var page in document.GetPages())
        {
            cancellationToken.ThrowIfCancellationRequested();
            var pageText = ContentOrderTextExtractor.GetText(page);
            if (string.IsNullOrWhiteSpace(pageText)) continue;
            AppendBounded(result, pageText, "\n\n");
        }
        return result.ToString();
    }

    private static void AppendBounded(StringBuilder result, string text, string separator)
    {
        if ((long)result.Length + text.Length + separator.Length > MaxTextCharacters)
            throw new DocumentExtractionException("В документе слишком много текста для первой версии. Ограничение — 120 000 символов.");
        if (result.Length > 0) result.Append(separator);
        result.Append(text);
    }
}

public sealed class DocumentExtractionException(string message, Exception? innerException = null)
    : Exception(message, innerException);