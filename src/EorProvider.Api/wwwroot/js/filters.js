// Progressive enhancement for the provider filters: submit on select/checkbox change and drop empty fields from the URL.
(function () {
  var form = document.getElementById('filters');
  if (!form) return;
  form.addEventListener('change', function (e) {
    var t = e.target;
    if (t.tagName === 'SELECT' || t.type === 'checkbox') form.requestSubmit();
  });
  form.addEventListener('submit', function () {
    Array.prototype.forEach.call(form.elements, function (el) {
      if (el.name && el.value === '') el.disabled = true;
    });
  });
  window.addEventListener('pageshow', function () {
    Array.prototype.forEach.call(form.elements, function (el) { el.disabled = false; });
  });
})();
