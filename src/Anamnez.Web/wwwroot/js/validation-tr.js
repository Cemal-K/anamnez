(function ($) {
    'use strict';
    if (!$ || !$.validator) return;

    function parseFlexibleNumber(value) {
        var compact = String(value).trim().replace(/\s+/g, '');
        var lastComma = compact.lastIndexOf(',');
        var lastDot = compact.lastIndexOf('.');
        if (lastComma >= 0 && lastDot >= 0) {
            compact = lastComma > lastDot
                ? compact.replace(/\./g, '').replace(',', '.')
                : compact.replace(/,/g, '');
        } else if (lastComma >= 0) {
            compact = compact.replace(',', '.');
        }
        return Number(compact);
    }

    $.validator.methods.number = function (value, element) {
        if (this.optional(element)) return true;
        var parsed = parseFlexibleNumber(value);
        return Number.isFinite(parsed);
    };

    $.validator.methods.range = function (value, element, param) {
        if (this.optional(element)) return true;
        var parsed = parseFlexibleNumber(value);
        var min = parseFlexibleNumber(param[0]);
        var max = parseFlexibleNumber(param[1]);
        return Number.isFinite(parsed) && parsed >= min && parsed <= max;
    };
})(window.jQuery);
