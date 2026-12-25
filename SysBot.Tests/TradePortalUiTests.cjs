const { test } = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const vm = require('node:vm');
const source = fs.readFileSync(path.join(__dirname, '../SysBot.Pokemon.WinForms/Resources/TradePortal.js'), 'utf8');
const flush = () => new Promise(resolve => setImmediate(resolve));

function harness() {
    const nodes = new Map();
    function node(id) {
        if (!nodes.has(id)) nodes.set(id, {
            textContent: id === 'queue-state' ? 'checking' : '', value: '', hidden: false, disabled: false,
            classList: { toggle() {}, remove() {}, add() {} },
            setAttribute() {}, removeAttribute() {}, closest() { return null; },
            replaceChildren() {}, append() {}, appendChild() {}, focus() {}, style: {}, dataset: {}
        });
        return nodes.get(id);
    }
    const mock = { authenticated: false, offline: false, queueRequests: 0, statusRequests: 0, previewRequests: 0, previewPayload: null, logoutMethod: '', delayQueue: null };
    const profile = { success: true, tradeCode: '12345678', tradeCount: 11, ot: 'Synthetic Trainer', tid: 123456, sid: 4000, lastTrade: 'Eevee', username: 'Synthetic' };
    const sandbox = {
        AbortController,
        window: { addEventListener() {}, setTimeout() {} },
        document: { getElementById: node, addEventListener() {}, documentElement: { lang: 'en' }, querySelectorAll() { return []; } },
        setTimeout() { return 1; }, clearTimeout() {}, setInterval() { return 2; }, clearInterval() {},
        console,
        fetch: async (url, options) => {
            let body;
            if (url.endsWith('/auth/me')) body = { authenticated: mock.authenticated, user: { username: 'Synthetic' } };
            else if (url.endsWith('/auth/config')) body = { discordConfigured: true };
            else if (url.endsWith('/auth/logout')) { mock.authenticated = false; mock.logoutMethod = options.method; body = { success: true }; }
            else if (url.endsWith('/profile')) body = profile;
            else if (url.endsWith('/files')) body = { success: true, files: [] };
            else if (url.endsWith('/preview')) { mock.previewRequests++; mock.previewPayload = JSON.parse(options.body); body = { success: true, previewToken: 'preview123', expiresInSeconds: 300, pokemon: 'Pikachu', level: 50, shiny: false, moves: ['Thunderbolt'] }; }
            else if (url.endsWith('/status')) { mock.statusRequests++; body = { success: true, queueOpen: true, ready: true, gameMode: 'SV' }; }
            else if (url.endsWith('/queue')) {
                mock.queueRequests++;
                if (mock.offline) throw new Error('network unavailable');
                if (mock.delayQueue) await mock.delayQueue;
                body = { success: true, queueOpen: true, activeTrade: null };
            } else body = { success: true };
            return { ok: true, status: 200, headers: { get: () => 'application/json' }, json: async () => body };
        },
    };
    vm.createContext(sandbox);
    vm.runInContext(source, sandbox);
    return { node, mock, run: script => vm.runInContext(script, sandbox) };
}

test('guest can see queue availability without fetching private queue', async () => {
    const h = harness();
    await h.run('initAuth()'); await flush();
    assert.equal(h.node('queue-state').textContent, 'open');
    assert.equal(h.mock.queueRequests, 0);
    assert.equal(h.mock.statusRequests, 1);
    assert.equal(h.node('submit-button').disabled, true);
});

test('logout revokes with POST and clears every private profile field', async () => {
    const h = harness();
    h.mock.authenticated = true;
    await h.run('initAuth()'); await flush();
    assert.equal(h.node('profile-code').textContent, '1234 5678');
    await h.run('logout()'); await flush();
    assert.equal(h.mock.logoutMethod, 'POST');
    for (const id of ['profile-code', 'profile-trainer', 'profile-count', 'profile-last', 'trainer-popover-tid', 'trainer-popover-sid'])
        assert.equal(h.node(id).textContent, '-');
    assert.equal(h.node('profile-code').disabled, true);
    assert.equal(h.node('trade-panel').hidden, true);
});

test('network failure does not retain a misleading open queue or permit submit', async () => {
    const h = harness();
    h.mock.authenticated = true;
    await h.run('initAuth()'); await flush();
    assert.equal(h.node('queue-state').textContent, 'open');
    h.mock.offline = true;
    await h.run('pollQueue()');
    assert.equal(h.node('queue-state').textContent, 'connectionLost');
    assert.equal(h.node('submit-button').disabled, true);
    h.mock.offline = false;
    await h.run('pollQueue()');
    assert.equal(h.node('queue-state').textContent, 'open');
    assert.equal(h.node('submit-button').disabled, true); // preview is still required
    assert.equal(h.node('preview-button').disabled, false);
});

test('slow queue requests never overlap and stale responses are ignored after logout', async () => {
    const h = harness();
    h.mock.authenticated = true;
    await h.run('initAuth()'); await flush();
    let release;
    h.mock.delayQueue = new Promise(resolve => { release = resolve; });
    const before = h.mock.queueRequests;
    const pending = h.run('pollQueue()');
    await h.run('pollQueue()');
    assert.equal(h.mock.queueRequests, before + 1);
    await h.run('logout()');
    release(); await pending; await flush();
    assert.equal(h.node('profile-code').textContent, '-');
    assert.equal(h.node('trade-panel').hidden, true);
});

test('valid preview enables submit and changed input invalidates it', async () => {
    const h = harness();
    h.mock.authenticated = true;
    await h.run('initAuth()'); await flush();
    h.node('showdown-set').value = 'Pikachu';
    assert.equal(h.node('submit-button').disabled, true);
    await h.run('previewTrade()');
    assert.equal(h.mock.previewRequests, 1);
    assert.equal(h.node('preview-card').hidden, false);
    assert.equal(h.node('preview-name').textContent, 'Pikachu');
    assert.equal(h.node('submit-button').disabled, false);
    h.node('showdown-set').value = 'Eevee';
    h.run('invalidatePreview()');
    assert.equal(h.node('preview-card').hidden, true);
    assert.equal(h.node('submit-button').disabled, true);
});

test('LGPE code presentation uses pictocodes instead of numeric code', () => {
    const h = harness();
    assert.equal(h.run('tradeCodeText({code:"12345678", pictocodes:["Pikachu","Eevee","Diglett"]})'), 'Pikachu · Eevee · Diglett');
    assert.equal(h.run('tradeCodeText({code:"12345678"})'), '1234 5678');
});
test('clone request never submits a stale Showdown set or uploaded file', async () => {
    const h = harness();
    h.mock.authenticated = true;
    await h.run('initAuth()'); await flush();
    h.run("state.tradeType='clone'; state.pkmFile={name:'old.pk9',base64:'abc'}");
    h.node('showdown-set').value = 'Pikachu';
    await h.run('previewTrade()');
    assert.equal(h.mock.previewPayload.tradeType, 'clone');
    assert.equal(h.mock.previewPayload.showdownSet, '');
    assert.equal(h.mock.previewPayload.pkmFileBase64, '');
});

test('Spanish builder labels generate canonical English Showdown syntax', async () => {
    const h = harness();
    h.run(`state.builderCatalog = {
        pokemon: [{ value: 'Pikachu', label: 'Pikachu' }],
        natures: [{ value: 'Timid', label: 'Miedosa' }],
        abilities: [{ value: 'Static', label: 'Elec. Estática' }],
        items: [{ value: 'Light Ball', label: 'Bola Luminosa' }],
        moves: [{ value: 'Thunderbolt', label: 'Rayo' }]
    }; state.builderActive = true;`);
    h.node('builder-pokemon').value = 'Pikachu';
    h.node('builder-nature').value = 'Miedosa';
    h.node('builder-ability').value = 'Elec. Estática';
    h.node('builder-item').value = 'Bola Luminosa';
    h.node('builder-move-1').value = 'Rayo';
    h.node('builder-level').value = '50';
    h.node('builder-shiny').checked = true;
    const set = h.run('buildShowdownSet()');
    assert.equal(set, ['Pikachu @ Light Ball', 'Ability: Static', 'Level: 50', 'Shiny: Yes', 'Timid Nature', '- Thunderbolt'].join('\n'));
});
