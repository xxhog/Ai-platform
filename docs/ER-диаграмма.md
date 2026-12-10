# ER-диаграмма Vektor

```mermaid
erDiagram
    USERS ||--o{ CONVERSATIONS : создает
    CONVERSATIONS ||--o{ MESSAGES : содержит

    USERS {
        string Id PK
        string Name UK
        string PasswordHash
        boolean IsAdmin
        datetime CreatedAt
        int RequestCount
        int RequestsToday
        date RequestDay
        datetime LastRequestAt
    }
    CONVERSATIONS {
        string Id PK
        string UserId FK
        string Title
        datetime CreatedAt
        datetime UpdatedAt
        string DocumentFileName
        text DocumentText
    }
    MESSAGES {
        string Id PK
        string ConversationId FK
        string Role
        text Content
        datetime CreatedAt
    }
```

`UserId` связывает каждый диалог с владельцем. Уникальный индекс имени запрещает повторную регистрацию с тем же именем. Удаление пользователя каскадно удаляет его диалоги и сообщения.
