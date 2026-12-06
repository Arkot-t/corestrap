/*
 * Prismstrap invite page.
 *
 * Turns the address fragment (#placeId=...&gameInstanceId=...) into a roblox://experiences/start link and shows a button to open it.
 *
 * - The data travels in the fragment, which browsers never send to a server: the site does not receive who invited whom, or where.
 * - Only three values are read and each is checked strictly. Anything else in the address is ignored and never copied to the link.
 * - The link always has the same scheme, host and path (roblox://experiences/start), the one Roblox documents for joining a place.
 *   Nothing here asks for a login, reads a cookie or contacts any server: the page has no network code at all.
 * - The page never opens the link by itself; the visitor presses the button.
 *
 * The checks mirror Models/InviteLink.cs. Scripts/Checks/invite-vectors.json is run against both, so they cannot drift apart.
 */
(function (root) {
  'use strict';

  var PLACE_ID = /^[1-9][0-9]{0,17}$/; // positive, below 10^18 (a Roblox place id is a 64-bit number; real ones are far smaller)
  var INSTANCE_ID = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;
  var MAX_LAUNCH_DATA = 200;
  var MAX_FRAGMENT = 1200;
  var BASE = 'roblox://experiences/start';

  function fail(code) { return { ok: false, error: code }; }

  // the same escaping as .NET's Uri.EscapeDataString, so a link looks the same wherever it was made
  function encode(value) {
    return encodeURIComponent(value).replace(/[!'()*]/g, function (c) {
      return '%' + c.charCodeAt(0).toString(16).toUpperCase();
    });
  }

  function hasControlCharacter(text) {
    for (var i = 0; i < text.length; i++) {
      var c = text.charCodeAt(i);
      if (c < 32 || c === 127) return true;
    }
    return false;
  }

  // one value, or null when the key is absent, or false when it appears more than once
  function read(params, key) {
    var all = params.getAll(key);
    if (all.length === 0) return null;
    return all.length === 1 ? all[0] : false;
  }

  function parseInvite(fragment) {
    var text = String(fragment === undefined || fragment === null ? '' : fragment);

    if (text.charAt(0) === '#') text = text.slice(1);
    if (text.length === 0) return fail('missing');
    if (text.length > MAX_FRAGMENT) return fail('place');

    var params = new URLSearchParams(text);

    var place = read(params, 'placeId');
    if (place === null || place === false || !PLACE_ID.test(place)) return fail('place');

    var instance = read(params, 'gameInstanceId');
    if (instance === false || (instance !== null && !INSTANCE_ID.test(instance))) return fail('instance');

    var launch = read(params, 'launchData');
    if (launch === false || (launch !== null && (launch.length > MAX_LAUNCH_DATA || hasControlCharacter(launch)))) return fail('launch');

    var link = BASE + '?placeId=' + place;
    if (instance !== null) link += '&gameInstanceId=' + instance.toLowerCase();
    if (launch !== null && launch.length > 0) link += '&launchData=' + encode(launch);

    return { ok: true, placeId: place, gameInstanceId: instance === null ? null : instance.toLowerCase(), deeplink: link };
  }

  var api = { parseInvite: parseInvite };

  if (typeof module !== 'undefined' && module.exports) module.exports = api;
  root.PrismstrapJoin = api;

  // ------------------------------------------------------------------ page

  if (typeof document === 'undefined') return;

  var TEXT = {
    en: {
      lead: 'Someone invited you to a game. Press the button to open it in Roblox.',
      server: 'This invite is for a specific server of the game (place {0}).',
      anyServer: 'This invite is for the game (place {0}).',
      open: 'Open in Roblox',
      copy: 'Copy link',
      copied: 'Link copied.',
      copyFailed: 'Your browser did not allow copying. Select the link by hand: {0}',
      missing: 'This address has no invite in it. Ask the person who sent it for a new link.',
      place: 'The game number in this invite is not valid, so nothing was opened.',
      instance: 'The server code in this invite is not valid, so nothing was opened.',
      launch: 'The extra data in this invite is not valid, so nothing was opened.'
    },
    es: {
      lead: 'Alguien te invitó a un juego. Pulsa el botón para abrirlo en Roblox.',
      server: 'Esta invitación es para un servidor concreto del juego (lugar {0}).',
      anyServer: 'Esta invitación es para el juego (lugar {0}).',
      open: 'Abrir en Roblox',
      copy: 'Copiar enlace',
      copied: 'Enlace copiado.',
      copyFailed: 'Tu navegador no permitió copiar. Selecciona el enlace a mano: {0}',
      missing: 'Esta dirección no contiene ninguna invitación. Pide un enlace nuevo a quien te lo envió.',
      place: 'El número de juego de esta invitación no es válido, así que no se abrió nada.',
      instance: 'El código de servidor de esta invitación no es válido, así que no se abrió nada.',
      launch: 'Los datos adicionales de esta invitación no son válidos, así que no se abrió nada.'
    }
  };

  var language = String((root.navigator && root.navigator.language) || 'en').toLowerCase().indexOf('es') === 0 ? 'es' : 'en';
  var t = TEXT[language];

  function format(template, value) { return template.replace('{0}', value); }
  function byId(id) { return document.getElementById(id); }

  function init() {
    var result = parseInvite(root.location.hash);

    if (language === 'es') {
      document.documentElement.lang = 'es';
      document.title = 'Unirse a un juego - Prismstrap';

      // the page is written in English; each element that has a Spanish text carries it in data-es (plain text, never markup)
      var translated = document.querySelectorAll('[data-es]');
      for (var i = 0; i < translated.length; i++) translated[i].textContent = translated[i].getAttribute('data-es');
    }

    if (!result.ok) {
      byId('join-error-text').textContent = t[result.error] || t.missing;
      byId('join-error').hidden = false;
      return;
    }

    byId('join-lead').textContent = t.lead;
    byId('join-details').textContent = format(result.gameInstanceId ? t.server : t.anyServer, result.placeId);

    var open = byId('join-open');
    open.textContent = t.open;
    open.href = result.deeplink;

    var copy = byId('join-copy');
    var status = byId('join-status');
    copy.textContent = t.copy;

    copy.addEventListener('click', function () {
      var done = function () { status.textContent = t.copied; };
      var failed = function () { status.textContent = format(t.copyFailed, result.deeplink); };

      if (root.navigator && root.navigator.clipboard && root.navigator.clipboard.writeText) {
        root.navigator.clipboard.writeText(result.deeplink).then(done, failed);
      } else {
        failed();
      }
    });

    byId('join-card').hidden = false;
  }

  if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', init);
  else init();
})(typeof window !== 'undefined' ? window : globalThis);
