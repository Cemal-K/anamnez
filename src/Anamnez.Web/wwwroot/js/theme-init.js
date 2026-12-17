(function () {
    'use strict';
    try {
        var saved = window.localStorage.getItem('anamnez-theme');
        var theme = saved === 'dark' ? 'dark' : 'light';
        document.documentElement.setAttribute('data-bs-theme', theme);
    } catch {
        // intentional: fallback to light theme when storage is unavailable
        document.documentElement.setAttribute('data-bs-theme', 'light');
    }
})();
