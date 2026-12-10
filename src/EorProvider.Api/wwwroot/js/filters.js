// Progressive enhancement for the provider filters: submit on checkbox change, a searchable country multi-select that
// submits when it closes, and no empty fields in the URL. Without JS the form still works with the Apply button.
(function () {
  var form = document.getElementById('filters');
  if (!form) return;

  var picker = document.getElementById('f-country');
  var changed = false;

  form.addEventListener('change', function (e) {
    var t = e.target;
    if (picker && picker.contains(t)) {
      changed = true;
      syncPicker();
      return;
    }
    if (t.tagName === 'SELECT' || t.type === 'checkbox') form.requestSubmit();
  });
  form.addEventListener('submit', function () {
    Array.prototype.forEach.call(form.elements, function (el) {
      if (el.name && el.value === '') el.disabled = true;
    });
  });
  window.addEventListener('pageshow', function () {
    Array.prototype.forEach.call(form.elements, function (el) { el.disabled = false; });
    if (picker) syncPicker();
  });

  if (!picker) return;

  var boxes = picker.querySelectorAll('input[type="checkbox"]');
  var search = picker.querySelector('[data-ms-search]');
  var value = picker.querySelector('[data-ms-value]');
  var empty = picker.querySelector('[data-ms-empty]');
  var max = parseInt(picker.getAttribute('data-max'), 10) || boxes.length;

  // Lowercase, accents removed, words separated by single spaces, with a leading space so ' ' + query matches word starts.
  function fold(s) {
    return ' ' + s.normalize('NFD').replace(/[̀-ͯ]/g, '').toLowerCase().replace(/[^a-z0-9]+/g, ' ').trim();
  }

  // Summary text and the selection limit: at the limit, unchecked boxes are disabled.
  function syncPicker() {
    var names = [];
    Array.prototype.forEach.call(boxes, function (box) {
      if (box.checked) names.push(box.parentNode.textContent.trim());
    });
    value.textContent = names.length === 0 ? 'Any country'
      : names.length <= 2 ? names.join(', ')
      : names.length + ' countries';
    Array.prototype.forEach.call(boxes, function (box) {
      box.disabled = !box.checked && names.length >= max;
    });
  }

  search.hidden = false;
  search.addEventListener('input', function () {
    var q = fold(search.value);
    var shown = 0;
    Array.prototype.forEach.call(boxes, function (box) {
      var label = box.parentNode;
      var match = q === ' ' || fold(label.textContent).indexOf(q) !== -1 || fold(box.value) === q;
      label.hidden = !match;
      if (match) shown++;
    });
    empty.hidden = shown > 0;
  });
  search.addEventListener('keydown', function (e) {
    if (e.key === 'Enter') e.preventDefault(); // Enter in the search box must not submit the whole form.
  });

  picker.addEventListener('toggle', function () {
    if (picker.open) {
      search.focus();
    } else if (changed) {
      changed = false;
      form.requestSubmit();
    }
  });
  picker.addEventListener('keydown', function (e) {
    if (e.key === 'Escape' && picker.open) {
      picker.open = false;
      picker.querySelector('summary').focus();
    }
  });
  document.addEventListener('click', function (e) {
    if (picker.open && !picker.contains(e.target)) picker.open = false;
  });
})();
