// The published service worker decides whether someone without a good connection can study. It runs
// here in a sandbox with a fake network and a fake cache: `node --test tests/service-worker/service-worker.test.mjs`.
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { test } from 'node:test';
import vm from 'node:vm';

const source = readFileSync(new URL('../../src/Citiz.Web/wwwroot/service-worker.published.js', import.meta.url), 'utf8');
const origin = 'https://citiz.example';
const answers = `${origin}/content/exams/dynamic-answers.json`;

function worker({ network, cached = {}, assets = [] }) {
  const stored = new Map(Object.entries(cached).map(([url, body]) => [url, new Response(body)]));
  const url = request => (typeof request === 'string' ? new URL(request, `${origin}/`).href : request.url);
  const cache = {
    match: async request => stored.get(url(request))?.clone(),
    put: async (request, response) => { stored.set(url(request), response); },
    addAll: async () => {},
  };
  const handlers = {};
  const timers = [];
  const self = {
    origin,
    assetsManifest: { version: 'test', assets },
    importScripts() {},
    addEventListener: (name, handler) => { handlers[name] = handler; },
  };
  vm.runInNewContext(source, {
    self, URL, Request, Response, Promise, console: { info() {} },
    caches: { open: async () => cache, keys: async () => [], delete: async () => true },
    fetch: request => network(url(request)),
    setTimeout: (callback, _delay, value) => { timers.push(() => callback(value)); },
  });

  return {
    stored,
    // The learner has waited as long as the worker makes them wait.
    runOutOfPatience: () => timers.splice(0).forEach(fire => fire()),
    async get(target, mode) {
      let response;
      const background = [];
      const request = mode ? { url: target, method: 'GET', mode } : new Request(target);
      handlers.fetch({ request, respondWith: promise => { response = promise; }, waitUntil: promise => background.push(promise) });
      return { response: await response, background: () => Promise.all(background) };
    },
  };
}

test('a correction published today is what the learner gets', async () => {
  const sw = worker({ cached: { [answers]: 'old' }, network: async () => new Response('new') });

  const { response } = await sw.get(answers);

  assert.equal(await response.text(), 'new');
  assert.equal(await sw.stored.get(answers).clone().text(), 'new');
});

for (const status of [404, 500, 503]) {
  test(`a ${status} from the server does not replace the copy the learner has`, async () => {
    const sw = worker({ cached: { [answers]: 'copy' }, network: async () => new Response('Service unavailable', { status }) });

    const { response } = await sw.get(answers);

    assert.equal(response.status, 200);
    assert.equal(await response.text(), 'copy');
    assert.equal(await sw.stored.get(answers).clone().text(), 'copy');
  });
}

test('without a network the copy is used', async () => {
  const sw = worker({ cached: { [answers]: 'copy' }, network: async () => { throw new TypeError('Failed to fetch'); } });

  const { response } = await sw.get(answers);

  assert.equal(await response.text(), 'copy');
});

test('a connection that never finishes shows the copy, and the late answer is kept for the next load', { timeout: 5000 }, async () => {
  let finish;
  const sw = worker({ cached: { [answers]: 'copy' }, network: () => new Promise(resolve => { finish = resolve; }) });

  const pending = sw.get(answers);
  await new Promise(resolve => setImmediate(resolve));
  sw.runOutOfPatience();
  const { response, background } = await pending;
  assert.equal(await response.text(), 'copy');

  finish(new Response('new'));
  await background();
  assert.equal(await sw.stored.get(answers).clone().text(), 'new');
});

test('with no copy the learner waits, and an error is an error', async () => {
  const down = worker({ network: async () => new Response('', { status: 503 }) });
  assert.equal((await down.get(answers)).response.status, 503);

  const offline = worker({ network: async () => { throw new TypeError('Failed to fetch'); } });
  await assert.rejects(offline.get(answers), /Failed to fetch/);
});

test('the app itself still comes from the cache first', async () => {
  const sw = worker({ cached: { [`${origin}/index.html`]: 'app' }, network: async () => { throw new Error('must not be asked'); } });

  const { response } = await sw.get(`${origin}/prepare`, 'navigate');

  assert.equal(await response.text(), 'app');
});
