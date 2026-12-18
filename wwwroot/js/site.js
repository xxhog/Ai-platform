const themeToggle = document.querySelector('#theme-toggle');

if (themeToggle) {
    const updateThemeButton = () => {
        const dark = document.documentElement.dataset.theme === 'dark';
        const label = dark ? 'Включить светлую тему' : 'Включить тёмную тему';
        themeToggle.setAttribute('aria-label', label);
        themeToggle.title = label;
        themeToggle.querySelector('span').textContent = dark ? '☀' : '☾';
        document.querySelector('meta[name="theme-color"]').content = dark ? '#111612' : '#f4f4f1';
    };

    themeToggle.addEventListener('click', () => {
        const theme = document.documentElement.dataset.theme === 'dark' ? 'light' : 'dark';
        document.documentElement.dataset.theme = theme;
        try { localStorage.setItem('vektor-theme', theme); } catch { }
        updateThemeButton();
    });

    updateThemeButton();
}
