// Google Analytics with Consent Mode v2 (basic mode): nothing is loaded from Google until the visitor accepts.
// The choice is kept in localStorage ('eorp-consent' = 'granted' | 'denied'); "Cookie settings" in the footer reopens the banner.
// Links with data-ga-event send a GA event on click (only once GA is loaded).
(function () {
  var script = document.currentScript;
  var id = script && script.dataset.gaId;
  if (!id) return;
  var storageKey = 'eorp-consent';
  var gaLoaded = false;
  var granted = false;

  function readChoice() {
    try { return window.localStorage.getItem(storageKey); } catch (e) { return null; }
  }

  function storeChoice(value) {
    try { window.localStorage.setItem(storageKey, value); } catch (e) { /* storage blocked: choice lasts for this page only */ }
  }

  function loadGa() {
    granted = true;
    if (gaLoaded) {
      window.gtag('consent', 'update', { analytics_storage: 'granted' });
      return;
    }
    gaLoaded = true;
    window.dataLayer = window.dataLayer || [];
    window.gtag = function () { window.dataLayer.push(arguments); };
    window.gtag('consent', 'default', {
      ad_storage: 'denied',
      ad_user_data: 'denied',
      ad_personalization: 'denied',
      analytics_storage: 'granted'
    });
    window.gtag('js', new Date());
    window.gtag('config', id);
    var tag = document.createElement('script');
    tag.async = true;
    tag.src = 'https://www.googletagmanager.com/gtag/js?id=' + encodeURIComponent(id);
    document.head.appendChild(tag);
  }

  function deleteGaCookies() {
    var host = window.location.hostname;
    var domains = ['', '; domain=' + host, '; domain=.' + host.replace(/^www\./, '')];
    document.cookie.split(';').forEach(function (pair) {
      var name = pair.split('=')[0].trim();
      if (name.indexOf('_ga') !== 0) return;
      domains.forEach(function (domain) {
        document.cookie = name + '=; expires=Thu, 01 Jan 1970 00:00:00 GMT; path=/' + domain;
      });
    });
  }

  function init() {
    var banner = document.getElementById('consent-banner');
    if (!banner) return;

    Array.prototype.forEach.call(document.querySelectorAll('[data-consent-settings]'), function (el) { el.hidden = false; });

    var choice = readChoice();
    if (choice === 'granted') loadGa();
    else if (choice !== 'denied') banner.hidden = false;

    banner.addEventListener('click', function (e) {
      var button = e.target.closest('[data-consent]');
      if (!button) return;
      var value = button.getAttribute('data-consent') === 'granted' ? 'granted' : 'denied';
      storeChoice(value);
      banner.hidden = true;
      if (value === 'granted') {
        loadGa();
      } else {
        granted = false;
        if (gaLoaded) window.gtag('consent', 'update', { analytics_storage: 'denied' });
        deleteGaCookies();
      }
    });

    document.addEventListener('click', function (e) {
      var open = e.target.closest('[data-consent-open]');
      if (open) {
        banner.hidden = false;
        var accept = banner.querySelector('[data-consent="granted"]');
        if (accept) accept.focus();
        return;
      }
      var link = e.target.closest('a[data-ga-event]');
      if (link && granted) {
        window.gtag('event', link.dataset.gaEvent, { provider: link.dataset.gaProvider, link_url: link.href });
      }
    });
  }

  if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', init);
  else init();
})();
