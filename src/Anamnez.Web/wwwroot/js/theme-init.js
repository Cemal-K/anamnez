try {
    document.documentElement.dataset.bsTheme = localStorage.getItem('anamnez-theme') === 'dark' ? 'dark' : 'light';
} catch {
    document.documentElement.dataset.bsTheme = 'light';
}
