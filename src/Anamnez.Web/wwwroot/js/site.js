const themeButton = document.getElementById('themeToggleBtn');
function showTheme() {
    const dark = document.documentElement.dataset.bsTheme === 'dark';
    themeButton.setAttribute('aria-pressed', String(dark));
    document.getElementById('themeToggleText').textContent = dark ? 'Açık Tema' : 'Koyu Tema';
}
if (themeButton) {
    showTheme();
    themeButton.onclick = () => {
        const root = document.documentElement;
        root.dataset.bsTheme = root.dataset.bsTheme === 'dark' ? 'light' : 'dark';
        showTheme();
        try { localStorage.setItem('anamnez-theme', root.dataset.bsTheme); }
        catch { themeButton.title = 'Tema seçimi yalnızca bu sayfada geçerli.'; }
    };
}

document.addEventListener('submit', event => {
    const message = event.target.dataset.confirm;
    if (message && !confirm(message)) event.preventDefault();
});
