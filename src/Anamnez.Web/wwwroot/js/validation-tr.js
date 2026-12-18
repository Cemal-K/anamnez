(function ($) {
    if (!$?.validator) return;
    Object.assign($.validator.messages, {
        required: 'Bu alanı doldurun.', date: 'Geçerli bir tarih girin.',
        min: 'Girilen değer çok küçük.', max: 'Girilen değer çok büyük.', step: 'Geçerli bir değer girin.'
    });
    function decimal(value) {
        let text = String(value).trim().replaceAll(' ', '');
        if (text.includes(',') && text.includes('.'))
            text = text.replaceAll(text.lastIndexOf(',') > text.lastIndexOf('.') ? '.' : ',', '');
        return text.replace(',', '.');
    }
    $.validator.methods.number = function (value, input) {
        const clean = String(value).trim().replaceAll(' ', '');
        if (/^[+-]?[1-9]\d{0,2}(\.\d{3})+$/.test(clean)) return false;
        return this.optional(input) || /^[+-]?(\d+\.?\d*|\.\d+)$/.test(decimal(value));
    };
    $.validator.methods.range = function (value, input, limits) {
        const n = Number(decimal(value));
        return this.optional(input) || (n >= Number(decimal(limits[0])) && n <= Number(decimal(limits[1])));
    };
})(window.jQuery);
