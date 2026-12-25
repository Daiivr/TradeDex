const { test } = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const vm = require('node:vm');
const source = fs.readFileSync(path.join(__dirname, '../SysBot.Pokemon.WinForms/Resources/TradePortal.js'), 'utf8');
const flush = () => new Promise(resolve => setImmediate(resolve));

function harness() {
    const nodes = new Map();
    function element(tag = '') {
        return { tagName: tag, textContent: '', value: '', hidden: false, disabled: false, checked: false,
            classList: { toggle() {}, remove() {}, add() {} }, setAttribute() {}, removeAttribute() {}, closest() { return null; },
            replaceChildren(...children) { this.children = children; }, append(...children) { this.children ||= []; this.children.push(...children); },
            appendChild(child) { this.append(child); }, focus() {}, style: {setProperty(name,value) { this[name]=value; }}, dataset: {} };
    }
    function node(id) {
        if (!nodes.has(id)) {
            nodes.set(id, element(id));
            nodes.get(id).textContent = id === 'queue-state' ? 'checking' : '';
        }
        return nodes.get(id);
    }
    const mock = { authenticated: false, offline: false, queueRequests: 0, statusRequests: 0, previewRequests: 0, previewPayload: null, logoutMethod: '', delayQueue: null };
    const profile = { success: true, tradeCode: '12345678', tradeCount: 11, ot: 'Synthetic Trainer', tid: 123456, sid: 4000, lastTrade: 'Eevee', username: 'Synthetic' };
    const sandbox = {
        AbortController,
        Option: function(label, value) { this.textContent = label; this.value = value; },
        window: { addEventListener() {}, setTimeout() {} },
        document: { getElementById: node, createElement: element, createDocumentFragment: () => element('fragment'), addEventListener() {}, documentElement: { lang: 'en' }, querySelectorAll() { return []; } },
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
    h.run('state.builderActive = false');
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

test('builder includes gender, IVs, EVs and Tera type with canonical Showdown syntax', () => {
    const h = harness();
    h.run(`state.language = 'Spanish'; state.builderCatalog = {
        pokemon: [{ value: 'Pikachu', label: 'Pikachu', genders: [0,1], abilities: ['Static'] }],
        natures: [], abilities: [{value:'Static',label:'Electricidad Estática'}], items: [],
        moves: [{value:'Thunderbolt',label:'Rayo',type:12}], types: [{value:'Electric',label:'Eléctrico',type:12}]
    }; state.mode = 'SV';`);
    h.node('builder-pokemon').value = 'Pikachu';
    h.node('builder-gender').value = '1';
    h.node('builder-ability').value = 'Electricidad Estática';
    h.node('builder-tera').value = 'Eléctrico';
    h.node('builder-iv-atk').value = '0';
    h.node('builder-iv-spe').value = '31';
    h.node('builder-ev-hp').value = '4';
    h.node('builder-ev-spa').value = '252';
    h.node('builder-ev-spe').value = '252';
    h.node('builder-move-1').value = 'Rayo';
    assert.equal(h.run('buildShowdownSet()'), ['Pikachu (F)', 'Ability: Static', 'Tera Type: Electric', 'EVs: 4 HP / 252 SpA / 252 Spe', 'IVs: 0 Atk / 31 Spe', '- Thunderbolt'].join('\n'));
    h.node('builder-ev-atk').value = '3';
    assert.equal(h.run('buildShowdownSet()'), null);
    h.node('builder-ev-atk').value = '2';
    assert.ok(h.run('buildShowdownSet()'));
    h.node('builder-iv-atk').value = '32';
    assert.equal(h.run('buildShowdownSet()'), null);
    h.node('builder-iv-atk').value = '0';
    h.node('builder-gender').value = '2';
    assert.equal(h.run('buildShowdownSet()'), null);
});
test('LA and LGPE ignore stale EV and Tera values and preserve zero IVs', () => {
    const h = harness();
    h.run(`state.builderCatalog = {pokemon: [{value:'Pikachu',label:'Pikachu',genders:[0,1]}],natures:[],abilities:[],items:[],moves:[],types:[]}; state.mode = 'LA';`);
    h.node('builder-pokemon').value = 'Pikachu';
    h.node('builder-ev-atk').value = '252';
    h.node('builder-tera').value = 'Electric';
    h.node('builder-iv-atk').value = '0';
    assert.equal(h.run('buildShowdownSet()'), 'Pikachu\nIVs: 0 Atk');
    h.run("state.mode = 'LGPE'");
    assert.equal(h.run('buildShowdownSet()'), 'Pikachu\nIVs: 0 Atk');
});
test('typed move badges and gender restrictions use catalog metadata', () => {
    const h = harness();
    h.run(`state.builderCatalog = {
      pokemon:[{value:'Magnemite',label:'Magnemite',species:81,types:[12,8],genders:[2],baseStats:[25,35,70,95,55,45],abilities:[]}],
      moves:[{value:'Thunderbolt',label:'Thunderbolt',type:12}], abilities:[],items:[],types:[{type:12,value:'Electric',label:'Electric'}]
    };`);
    h.node('builder-pokemon').value='Magnemite';
    h.node('builder-move-1').value='Thunderbolt';
    h.run('updateBuilderVisuals(true)');
    assert.equal(h.node('builder-gender').value,'2');
    assert.equal(h.node('builder-gender').disabled,true);
    assert.equal(h.node('builder-types').children.length,2);
    assert.equal(h.node('builder-move-icon-1').children[0].className,'type-badge type-12 type-icon-only');
    assert.equal(h.node('builder-base-spa').textContent,95);
});

test('Hisui and Kanto export real game training clauses, never hidden EVs', () => {
    const h = harness();
    h.run(`state.builderCatalog={pokemon:[{value:'Pikachu',label:'Pikachu'}],natures:[],abilities:[],items:[],moves:[],types:[],balls:[{value:'LAPoke',label:'Poké Ball'}]}; state.mode='LA';`);
    h.node('builder-pokemon').value='Pikachu';
    h.node('builder-alpha').value='yes';
    h.node('builder-special-hp').value='10';
    h.node('builder-special-atk').value='0';
    h.node('builder-ball').value='LAPoke';
    h.node('builder-ev-atk').value='252';
    assert.equal(h.run('buildShowdownSet()'), 'Pikachu\nAlpha: Yes\nCapture Ball: LAPoke\nEffort Levels: 10 HP / 0 Atk');
    h.node('builder-special-atk').value='11';
    assert.equal(h.run('buildShowdownSet()'), null);
    h.run("state.mode='LGPE'; state.builderCatalog.balls=[]");
    h.node('builder-special-atk').value='200';
    assert.equal(h.run('buildShowdownSet()'), 'Pikachu\nAwakening Values: 10 HP / 200 Atk');
});

test('Galar, Sinnoh, Paldea and Lumiose emit only the selected game traits', () => {
    const h=harness();
    h.run(`state.builderCatalog={pokemon:[{value:'Pikachu',label:'Pikachu'}],natures:[],abilities:[],items:[],moves:[],types:[],balls:[]}; state.mode='SWSH'`);
    h.node('builder-pokemon').value='Pikachu';
    h.node('builder-gmax').value='no';h.node('builder-dynamax').value='0';
    h.node('builder-scale').value='255';h.node('builder-alpha').value='no';
    h.node('builder-contest-cool').value='100';h.node('builder-friendship').value='0';
    assert.equal(h.run('buildShowdownSet()'),'Pikachu\nGigantamax: No\nDynamax Level: 0\nPortal Friendship: 0');
    h.run("state.mode='BDSP'");
    assert.equal(h.run('buildShowdownSet()'),'Pikachu\nPortal Friendship: 0\nContest Stats: 100 Cool');
    h.run("state.mode='SV'");
    assert.equal(h.run('buildShowdownSet()'),'Pikachu\nPortal Scale: 255\nPortal Friendship: 0');
    h.run("state.mode='PLZA'");
    assert.equal(h.run('buildShowdownSet()'),'Pikachu\nAlpha: No\nPortal Scale: 255\nPortal Friendship: 0');
});

test('the workbench switches pages without invalidating a checked preview', () => {
    const h=harness();
    h.run("state.previewToken='sample'; setWorkbenchPage('training')");
    assert.equal(h.node('workbench-training').hidden,false);
    assert.equal(h.node('workbench-details').hidden,true);
    assert.equal(h.run('state.previewToken'),'sample');
    h.run("setWorkbenchPage('game')");
    assert.equal(h.node('workbench-training').hidden,true);
    assert.equal(h.node('workbench-game').hidden,false);
});

test('real move icons and separate Tera icons use the bot manifest, including Stellar', () => {
    const h = harness();
    h.run(`const sprites='/trade-icons/pkhex-25.12.21/';
      const icons={types:[],tera:[]};
      icons.types[12]={url:sprites+'type-12.png',fallback:'https://cdn.discordapp.com/emojis/123456789012345678.png?size=64&quality=lossless'};
      icons.tera[12]={url:sprites+'tera-12.png'};
      icons.tera[18]={url:sprites+'tera-99.png'};
      applyIconManifest(icons);
      appendType($('move'),12,true);
      appendType($('tera'),12,true,'tera');
      appendType($('stellar'),99,true,'tera');`);
    const icon = id => h.node(id).children[0].children[0].children[0];
    assert.match(icon('move').src,/type-12\.png$/);
    assert.match(icon('tera').src,/tera-12\.png$/);
    assert.match(icon('stellar').src,/tera-99\.png$/);
    icon('move').onerror();
    assert.match(icon('move').src,/cdn\.discordapp\.com\/emojis\/123456789012345678\.png/);
    icon('move').onerror();
    assert.equal(icon('move').hidden,true);
    assert.equal(h.node('move').children[0].children[0].children[1].hidden,false);
});

test('untrusted icon URLs are rejected and the type remains labeled', () => {
    const h = harness();
    h.run(`state.icons={types:[],tera:[]};state.icons.types[12]={url:'https://attacker.invalid/icon.png'};appendType($('move'),12,true)`);
    const wrapper=h.node('move').children[0].children[0];
    assert.equal(wrapper.children.length,1);
    assert.equal(wrapper.children[0].tagName,'span');
    assert.equal(wrapper.children[0].hidden,false);
});

test('PKHeX gender artwork is available for male, female and genderless, and rejects arbitrary local paths', () => {
    const h = harness();
    h.run(`const root='/trade-icons/pkhex-25.12.21/';
      for (let gender=0;gender<3;gender++)
        appendAssetIcon($('gender-'+gender),{url:root+'gender-'+gender+'.png'},genderIcon(gender),genderLabel(gender));`);
    for (let gender=0;gender<3;gender++)
        assert.equal(h.node('gender-'+gender).children[0].children[0].src,'/trade-icons/pkhex-25.12.21/gender-'+gender+'.png');
    assert.equal(h.run("safeIconUrl('/trade-icons/pkhex-25.12.21/../gender-0.png')"),'');
    assert.equal(h.run("safeIconUrl('/trade-icons/pkhex-25.12.21/gender-3.png')"),'');
});

test('capture Ball displays the correct PKHeX sprite in builder and draft, without claiming a Ball for Auto', () => {
    const h = harness();
    h.run(`state.builderCatalog = {pokemon:[{value:'Pikachu',label:'Pikachu',genders:[0,1]}],abilities:[],items:[],moves:[],types:[],
      balls:[{value:'Poke',label:'Poké Ball',type:4},{value:'LAPoke',label:'Hisui Poké Ball',type:28}]};
      state.icons={types:[],tera:[],balls:[]};
      for (const id of [4,28]) state.icons.balls[id]={url:'/trade-icons/pkhex-25.12.21/ball-'+id+'.png'};`);
    h.node('builder-pokemon').value='Pikachu';
    h.run('updateBuilderVisuals(true)');
    assert.equal(h.node('builder-ball-label-icon').children[0].children[0].src,'/trade-icons/pkhex-25.12.21/ball-4.png');
    assert.equal(h.node('draft-ball-row').hidden,false);
    assert.equal(h.node('builder-ball-icon').children.length,0);
    assert.equal(h.node('draft-ball').children.length,1);
    h.node('builder-ball').value='LAPoke';
    h.run('updateBuilderVisuals()');
    for (const id of ['builder-ball-icon','draft-ball']) {
        assert.equal(h.node(id).children[0].children[0].src,'/trade-icons/pkhex-25.12.21/ball-28.png');
    }
    assert.equal(h.node('draft-ball').children[1].textContent,'Hisui Poké Ball');
});

test('verified capture Ball is visible using the server Ball ID, even when its label is absent', () => {
    const h = harness();
    h.run(`state.icons={types:[],tera:[],balls:[]};
      state.icons.balls[4]={url:'/trade-icons/pkhex-25.12.21/ball-4.png'};
      state.icons.balls[28]={url:'/trade-icons/pkhex-25.12.21/ball-28.png'};
      state.builderCatalog={balls:[{type:28,label:'Hisui Poké Ball'}]};
      renderPreview({pokemon:'Pikachu',ballId:28});`);
    assert.equal(h.node('preview-ball-row').hidden,false);
    assert.equal(h.node('preview-ball').children[0].children[0].src,'/trade-icons/pkhex-25.12.21/ball-28.png');
    assert.equal(h.node('preview-ball').children[1].textContent,'Hisui Poké Ball');
    assert.equal(h.node('preview-game-row').hidden,true);
    h.run("renderPreview({pokemon:'Pikachu',ballId:4,ball:'Poké Ball'})");
    assert.equal(h.node('preview-ball').children[0].children[0].src,'/trade-icons/pkhex-25.12.21/ball-4.png');
    assert.equal(h.node('preview-ball').children[1].textContent,'Poké Ball');
    h.run("renderPreview({tradeType:'clone',pokemon:'Clone'})");
    assert.equal(h.node('preview-ball-row').hidden,true);
    assert.equal(h.node('preview-ball').children.length,0);
});

test('batch preview shows each Pokémon’s own capture Ball', () => {
    const h = harness();
    h.run(`state.icons={types:[],tera:[],balls:[]};
      for (const id of [4,28]) state.icons.balls[id]={url:'/trade-icons/pkhex-25.12.21/ball-'+id+'.png'};
      renderPreview({tradeType:'batch',requested:[
        {pokemon:'Pikachu',level:50,ballId:4,ball:'Poké Ball'},
        {pokemon:'Eevee',level:50,ballId:28,ball:'Hisui Poké Ball'}]});`);
    const rows=h.node('preview-batch-list').children;
    assert.equal(rows.length,2);
    assert.equal(rows[0].children[0].children[2].children[0].children[0].src,'/trade-icons/pkhex-25.12.21/ball-4.png');
    assert.equal(rows[1].children[0].children[2].children[0].children[0].src,'/trade-icons/pkhex-25.12.21/ball-28.png');
});
