// Tests for docs/join/join.js, run with: node Scripts/Checks/join.test.js
// Uses only Node's own modules. Shares its vectors with Prismstrap.Tests/InviteLinkTests.cs.
'use strict';

const assert = require('assert');
const fs = require('fs');
const path = require('path');

const { parseInvite } = require('../../docs/join/join.js');
const vectors = JSON.parse(fs.readFileSync(path.join(__dirname, 'invite-vectors.json'), 'utf8'));

let count = 0;
function check(name, fn) {
  try {
    fn();
    count++;
  } catch (error) {
    console.error('FAIL: ' + name + '\n' + error.message);
    process.exitCode = 1;
  }
}

for (const v of vectors.valid) {
  check('valid ' + v.fragment, () => {
    const r = parseInvite('#' + v.fragment);
    assert.strictEqual(r.ok, true);
    assert.strictEqual(r.deeplink, v.deeplink);
  });
}

for (const v of vectors.parseOnly) {
  check('parseOnly ' + v.comment, () => {
    const r = parseInvite(v.fragment);
    assert.strictEqual(r.ok, true);
    assert.strictEqual(r.deeplink, v.deeplink);
  });
}

for (const fragment of vectors.invalidFragments) {
  check('invalid ' + JSON.stringify(fragment), () => {
    assert.strictEqual(parseInvite(fragment).ok, false);
    assert.strictEqual(parseInvite('#' + fragment).ok, false);
  });
}

const guid = '0b7d7a3c-5c6a-4e2e-9a11-3f6d2b9c8e10';

check('launch data of the limit is accepted, one more is not', () => {
  assert.strictEqual(parseInvite('placeId=1&launchData=' + 'x'.repeat(200)).ok, true);
  assert.strictEqual(parseInvite('placeId=1&launchData=' + 'x'.repeat(201)).ok, false);
});

check('a very long address is refused', () => {
  assert.strictEqual(parseInvite('placeId=1&launchData=' + 'x'.repeat(5000)).ok, false);
});

check('non-string input does not throw', () => {
  for (const input of [undefined, null, 5, {}, []]) assert.doesNotThrow(() => parseInvite(input));
  assert.strictEqual(parseInvite(undefined).ok, false);
  assert.strictEqual(parseInvite(null).ok, false);
});

check('error codes tell what is wrong', () => {
  assert.strictEqual(parseInvite('').error, 'missing');
  assert.strictEqual(parseInvite('placeId=x').error, 'place');
  assert.strictEqual(parseInvite('placeId=1&gameInstanceId=x').error, 'instance');
  assert.strictEqual(parseInvite('placeId=1&launchData=%00').error, 'launch');
});

check('the link always has the one fixed scheme, host and path', () => {
  const inputs = [
    'placeId=1&gameInstanceId=' + guid,
    'placeId=1&launchData=' + encodeURIComponent('roblox-player://x?a=b&placeId=9'),
    'placeId=1&launchData=' + encodeURIComponent('../../../x'),
    'placeId=1&launchData=' + encodeURIComponent('javascript:alert(1)')
  ];

  for (const input of inputs) {
    const r = parseInvite(input);
    assert.strictEqual(r.ok, true);
    assert.ok(r.deeplink.startsWith('roblox://experiences/start?placeId=1'), r.deeplink);
    assert.strictEqual(r.deeplink.split('?').length, 2, 'only one query string');
    // everything after the fixed prefix is made of encoded values: no stray separators from the launch data
    const query = r.deeplink.split('?')[1];
    assert.deepStrictEqual(query.split('&').map(p => p.split('=')[0]).filter(k => !['placeId', 'gameInstanceId', 'launchData'].includes(k)), []);
  }
});

check('launch data cannot add parameters to the link', () => {
  const r = parseInvite('placeId=1&launchData=' + encodeURIComponent('x&accessCode=secret&placeId=2'));
  assert.strictEqual(r.ok, true);
  assert.ok(!/[?&]accessCode=/.test(r.deeplink), r.deeplink);
  assert.strictEqual(r.deeplink.split('&').length, 2);
});


// the page says it has no network code, reads no cookie and runs only its own script: hold it to that
const source = fs.readFileSync(path.join(__dirname, '..', '..', 'docs', 'join', 'join.js'), 'utf8');
const html = fs.readFileSync(path.join(__dirname, '..', '..', 'docs', 'join', 'index.html'), 'utf8');

check('the script has no network, storage, cookie or dynamic-code calls', () => {
  const code = source.replace(/\/\*[\s\S]*?\*\//g, '').replace(/^\s*\/\/.*$/gm, '');
  for (const word of ['fetch(', 'XMLHttpRequest', 'WebSocket', 'sendBeacon', 'EventSource', 'document.cookie', 'localStorage', 'sessionStorage', 'indexedDB', 'eval(', 'new Function', 'importScripts', 'document.write', 'innerHTML', 'location.href', 'location.assign', 'location.replace', 'window.open']) {
    assert.ok(!code.includes(word), 'found ' + word);
  }
});

check('the page loads nothing from other sites and has no inline script', () => {
  assert.ok(/Content-Security-Policy[^>]*default-src 'none'/.test(html));
  assert.ok(/script-src 'self'/.test(html));
  assert.ok(!/<script(?![^>]*\ssrc=)[^>]*>/i.test(html), 'inline script');
  for (const tag of html.match(/<(script|img|link|iframe|source)\b[^>]*>/gi) || []) {
    const url = /(?:src|href|srcset)="([^"]*)"/i.exec(tag);
    if (url) assert.ok(!/^(https?:)?\/\//i.test(url[1]), 'external resource: ' + tag);
  }
});

console.log(count + ' checks passed' + (process.exitCode ? ' (some failed)' : ''));
