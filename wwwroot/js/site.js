// Please see documentation at https://learn.microsoft.com/aspnet/core/client-side/bundling-and-minification
// for details on configuring this project to bundle and minify static web assets.

// Write your JavaScript code.

// ondalik sayi: 5,00 ve 5.00 ikisi de kabul edilir
$(function () {
    $(document).on('change blur', 'input[data-val-number]', function () {
        this.value = this.value.replace(',', '.');
    });
    if ($.validator) {
        $.validator.methods.number = function (v, el) {
            return this.optional(el) || /^-?\d+([.,]\d+)?$/.test(v);
        };
        $.validator.methods.range = function (v, el, p) {
            var n = parseFloat(String(v).replace(',', '.'));
            return this.optional(el) || (n >= p[0] && n <= p[1]);
        };
    }
});