const state = {
    authenticated: false,
    polling: null,
    pollGeneration: 0,
    authEpoch: 0,
    queueVersion: 0,
    queueOpen: false,
    queueInFlight: false,
    submitBusy: false,
    previewBusy: false,
    previewToken: '',
    previewExpires: 0,
    previewGeneration: 0,
    previewTimer: null,
    history: [],
    historyView: false,
    tradeType: 'specific',
    tradeTypes: null,
    tradeTypesSignature: '',
    builderActive: false,
    icons: null,
    workbenchPage: 'details',
    builderCatalog: null,
    builderCatalogPromise: null,
    loginPopup: null,
    language: 'English',
    mode: 'SV',
    lastTradeState: null,
    pkmFile: null,
    composerOpen: false,
    terminalSignature: '',
    terminalTypingRun: 0,
    terminalTradeKey: '',
    terminalTypingQueue: Promise.resolve(),
    confettiTradeKey: '',
    profileRefreshTradeKey: '',
    recentFiles: [],
    activityPolling: null,
    activitySeen: new Set(),
    activityQueue: [],
    activityPlaying: false,
    activityBootstrapped: false,
};

const $ = (id) => document.getElementById(id);
const STAT_KEYS = ['hp','atk','def','spa','spd','spe'];
const STAT_NAMES = ['HP','Atk','Def','SpA','SpD','Spe'];
const TYPE_KEYS = ['Normal','Fighting','Flying','Poison','Ground','Rock','Bug','Ghost','Steel','Fire','Water','Grass','Electric','Psychic','Ice','Dragon','Dark','Fairy','Stellar'];
const hasEVs = () => !['LA', 'LGPE'].includes(state.mode);
const specialTraining = () => state.mode === 'LA' ? { key:'effort', max:10, label:'builderEffort', command:'Effort Levels' } :
    state.mode === 'LGPE' ? { key:'awakening', max:200, label:'builderAwakening', command:'Awakening Values' } : null;
const CONTEST_KEYS = ['cool','beauty','cute','smart','tough','sheen'];
const WORKBENCH_PAGES = ['details','training','moves','game'];
const REGION_DETAILS = {
    SV: { partner:906, symbol:'✧' },
    SWSH: { partner:813, symbol:'ϟ', launcher:true },
    BDSP: { partner:393, symbol:'◆', launcher:true },
    LA: { partner:722, symbol:'◉' },
    LGPE: { partner:133, symbol:'★', launcher:true },
    PLZA: { partner:152, symbol:'Z' },
};

function setMenuScreen(menu, focus = false) {
    const panel = $('trade-panel');
    const home = menu && REGION_DETAILS[state.mode]?.launcher;
    panel.dataset.screen = home ? 'menu' : 'edit';
    if (!focus) return;
    const destination = home ? panel.querySelector('[aria-pressed="true"][data-trade-kind]') : $('menu-back');
    destination?.focus({preventScroll:true});
    panel.scrollIntoView({block:'start'});
}

function applyRegionTheme() {
    closeChoice();
    const key = Object.hasOwn(REGION_DETAILS,state.mode) ? state.mode : 'SV';
    const theme = REGION_DETAILS[key];
    const id = key.toLowerCase();
    const layout = $('layout-' + id).content;
    if (layout && $('trade-panel').dataset.layout !== id) {
        $('trade-panel').dataset.layout = id;
        const view = layout.cloneNode(true);
        const slots = { title:'trade-hero', modes:'mode-menu', hint:'trade-type-help',
            editor:'workbench', summary:'request-dock', actions:'order' };
        view.querySelectorAll('[data-i18n]').forEach(node => node.textContent = t(node.dataset.i18n));
        // Move live elements, including their event listeners and the currently chosen file.
        view.querySelectorAll('slot').forEach(slot => slot.replaceWith($(slots[slot.name])));
        leagueSize?.disconnect();
        $('trade-panel').replaceChildren(view);
        const card = $('trade-panel').querySelector('.league-card');
        if (card) leagueSize?.observe(card);
        document.documentElement.dataset.region = id;
        setMenuScreen(true);
        renderTradeKindCards();
    }
    $('station-crest-mark').setAttribute('href', '#crest-' + id);
    $('region-title').textContent = $('welcome-title').textContent = t('menu' + key);
    $('region-subtitle').textContent = $('mode-state').textContent = modeLabel(state.mode);
    document.querySelectorAll('.partner-art').forEach(img => img.src = '/portal-scenes/' + theme.partner + '.png');
    $('feature-emblem').textContent = theme.symbol;
    $('feature-title').textContent = t('featureTitle' + key);
    $('feature-description').textContent = t('featureDescription' + key);
    $('feature-note').textContent = t('featureNote' + key);
    $('regional-feature-title').textContent = t('featureTitle' + key);
    $('regional-feature-description').textContent = t('featureDescription' + key);
    $('regional-feature-glyph').textContent = theme.symbol;
    renderSiteGuide();
}

// Measure layout pixels before the League Card's rotation. Allow italic glyphs
// to overhang, and wrap exceptionally long usernames at a readable size.
function fitLeagueName() {
    const [label] = document.querySelectorAll('[data-trainer-name]');
    const width = label?.clientWidth;
    if (!width || !label.textContent) return;
    label.style.removeProperty('font-size');
    label.style.width = 'max-content';
    const natural = label.offsetWidth;
    const size = parseFloat(getComputedStyle(label).fontSize);
    label.style.removeProperty('width');
    if (natural > width) {
        const fitted = Math.floor(size * (width - 2) / natural);
        const minimum = Math.max(14, size / 2);
        // Once a single line would be too small, make use of both lines.
        const twoLines = Math.min(size * .62, fitted * 1.8);
        label.style.fontSize = Math.max(14, Math.floor(fitted >= minimum ? fitted : twoLines)) + 'px';
    }
}

const leagueSize = window.ResizeObserver ? new ResizeObserver(fitLeagueName) : null;
if (!leagueSize) window.addEventListener('resize', fitLeagueName);
document.fonts?.addEventListener('loadingdone', fitLeagueName);

function updateLeagueCard(profile) {
    document.querySelectorAll('[data-trade-count]').forEach(node =>
        node.textContent = profile ? String(profile.tradeCount ?? 0).padStart(3, '0') : '');
    const name = String(profile?.ot || profile?.username || '').trim();
    document.querySelectorAll('[data-trainer-name]').forEach(label => {
        if (label.textContent === name) return;
        // Keep the original text intact. Prefer natural breaks in joined names.
        const parts = name.split(/(?<=[a-z])(?=[A-Z])/);
        label.replaceChildren();
        parts.forEach((part, index) => {
            if (index) label.append(document.createElement('wbr'));
            label.append(part);
        });
        label.style.wordBreak = parts.length === 1 && !/\s/.test(name) ? 'break-all' : '';
        fitLeagueName();
    });
}
// Animate the height between real layouts. A second click starts from the
// currently visible height and replaces the previous animation.
let editorResize;
function switchEditorView(change) {
    const editor = $('workbench');
    if (!editor.animate || !window.matchMedia('(prefers-reduced-motion: no-preference)').matches) {
        change();
        return;
    }
    const from = editor.offsetHeight;
    editorResize?.cancel();
    change();
    const to = editor.offsetHeight;
    if (!from || !to || from === to) return;
    // Only clip the changing height. Galar’s slanted heading and tabs extend past both side edges.
    editorResize = editor.animate([
        { height:from + 'px', overflowY:'clip' },
        { height:to + 'px', overflowY:'clip' },
    ], { duration:220, easing:'cubic-bezier(.2,.78,.2,1)' });
}

function selectWorkbenchPage(page) {
    if (page === state.workbenchPage) return;
    const forward = WORKBENCH_PAGES.indexOf(page) > WORKBENCH_PAGES.indexOf(state.workbenchPage);
    $('builder-panel').dataset.direction = forward ? 'forward' : 'back';
    switchEditorView(() => setWorkbenchPage(page));
}

function setWorkbenchPage(page) {
    if (!WORKBENCH_PAGES.includes(page)) return;
    state.workbenchPage = page;
    $('regional-feature-shortcut').hidden = page === 'game';
    for (const id of WORKBENCH_PAGES) {
        $('workbench-' + id).hidden = id !== page;
        $('workbench-tab-' + id).setAttribute('aria-pressed', String(id === page));
    }
}
function tradeHelp(id) {
    const max = state.tradeTypes?.find(option => option.id === 'batch')?.maxBatch || 4;
    const help = { specific:'specificHelp', mystery:'mysteryHelp', mysteryEgg:'mysteryEggHelp',
        clone:'cloneHelp', fixOt:'fixOtHelp', batch:'batchHelp', guide:'guideButtonTitle', history:'history' };
    return t(help[id] || 'specificHelp', { max });
}

function renderTradeKindCards() {
    const container = $('trade-kind-grid');
    const options = state.tradeTypes || [{id:'specific',available:true}];
    const signature = JSON.stringify([state.mode,options]);
    const symbols = ['specific','mystery','mysteryEgg','clone','fixOt','batch','history','guide'];
    if (container.dataset.signature !== signature) {
        container.dataset.signature = signature;
        const entries = state.mode === 'BDSP' ? [...options,{id:'history',link:true},{id:'guide',link:true}] : options;
        // Reserve room for every hint so hovering an icon never moves the menu under the pointer.
        $('hint-measure').replaceChildren(...entries.map(({id}) => {
            const measure = document.createElement('span');
            measure.textContent = tradeHelp(id);
            return measure;
        }));
        container.replaceChildren(...entries.map(({id,link,available}) => {
            const button = document.createElement('button');
            button.type = 'button';
            button.className = 'trade-kind';
            if (!link) {
                button.dataset.tradeKind = id;
                button.setAttribute('aria-disabled',String(!available));
            }
            const glyph = document.createElement('span');
            glyph.className = 'trade-kind-icon';
            glyph.setAttribute('aria-hidden','true');
            const icon = symbols.includes(id) ? id : 'specific';
            glyph.innerHTML = '<svg class="menu-icon"><use href="#icon-' + icon + '"/></svg>';
            const name = document.createElement('span');
            name.className = 'trade-kind-label';
            name.textContent = t(link ? id : tradeTypeLabel(id));
            button.append(glyph,name);
            if (REGION_DETAILS[state.mode]?.launcher) {
                button.onfocus = button.onmouseenter = () => $('trade-hint').textContent = tradeHelp(id);
                button.onblur = button.onmouseleave = () => $('trade-hint').textContent = tradeHelp(state.tradeType);
            }
            button.onclick = event => {
                if (id === 'history') return setHistoryView(true);
                if (id === 'guide') { event.stopPropagation(); return $('guide-button').click(); }
                if (state.tradeType !== id) {
                    $('trade-type').value = id;
                    changeTradeType();
                }
                if (REGION_DETAILS[state.mode]?.launcher) setMenuScreen(false,true);
            };
            return button;
        }));
    }
    $('selected-mode').textContent = t(tradeTypeLabel(state.tradeType));
    $('request-symbol').setAttribute('href','#icon-' + (symbols.includes(state.tradeType) ? state.tradeType : 'specific'));
    document.querySelectorAll('[data-trade-kind]').forEach(button =>
        button.setAttribute('aria-pressed',String(button.dataset.tradeKind === state.tradeType)));
}

function navigateTradeMenu(event) {
    if (!event.key.startsWith('Arrow')) return;
    const buttons = Array.from(this.children);
    const current = buttons.indexOf(event.target);
    if (current < 0) return;
    const columns = getComputedStyle(this).gridTemplateColumns.split(' ').length;
    const step = {ArrowLeft:-1, ArrowRight:1, ArrowUp:-columns, ArrowDown:columns}[event.key];
    if (!step) return;
    event.preventDefault();
    buttons[(current + step + buttons.length) % buttons.length].focus();
}
function showDraft() {
    const builder = state.tradeType === 'specific' && state.builderActive;
    $('draft-card').hidden = !builder;
    $('draft-placeholder').hidden = builder;
}

const genderLabel = gender => t(['builderMale','builderFemale','builderGenderless'][gender] || 'builderOptional');
const genderIcon = gender => ['♂','♀','⚲'][gender] || '◌';
function selectedChoice(choices, input) {
    const value = findBuilderChoice(choices, input);
    return choices?.find(choice => choice.value === value);
}
// PKHeX artwork is served locally; validated Discord emoji URLs are optional fallbacks.
function safeIconUrl(value) {
    return typeof value === 'string' && (/^https:\/\/cdn\.discordapp\.com\/emojis\/[0-9]{17,20}\.(png|gif)\?size=64&quality=lossless$/.test(value) ||
        /^\/trade-icons\/pkhex-25\.12\.21\/(?:type-(?:0[0-9]|1[0-7]|99)|tera-(?:0[0-9]|1[0-7]|99)|gender-[012]|ball-(?:[1-9]|[12][0-9]|3[0-7])|shiny|square-shiny|alpha|gigantamax)\.png$/.test(value)) ? value : '';
}
function applyIconManifest(icons) {
    if (icons && Array.isArray(icons.types) && Array.isArray(icons.tera)) state.icons = icons;
}
function ballAsset(id) {
    return Number.isInteger(id) && id > 0 && id <= 37 ? state.icons?.balls?.[id] : null;
}
// The preview's actual Ball ID is authoritative, even if its display name is absent.
function previewBall(pokemon) {
    if (!pokemon) return null;
    const asset = ballAsset(pokemon.ballId);
    const label = pokemon.ball || state.builderCatalog?.balls?.find(choice => choice.type === pokemon.ballId)?.label;
    return asset || label ? { asset, label: label || t('builderBall') } : null;
}
function appendAssetIcon(container, asset, fallbackText = '', title = '') {
    const url = safeIconUrl(asset?.url);
    const fallback = safeIconUrl(asset?.fallback);
    if (!url && !fallback && !fallbackText) return;
    const wrap = document.createElement('span');
    wrap.className = 'portal-asset-icon';
    wrap.setAttribute('aria-hidden', 'true');
    if (title) wrap.title = title;
    const text = document.createElement('span');
    text.className = 'portal-icon-fallback';
    text.textContent = fallbackText;
    text.hidden = Boolean(url || fallback);
    if (url || fallback) {
        const img = document.createElement('img');
        img.alt = '';
        img.className = 'portal-icon-image';
        img.referrerPolicy = 'no-referrer';
        img.decoding = 'async';
        let currentUrl = url || fallback;
        img.onerror = () => {
            if (fallback && currentUrl !== fallback) {
                currentUrl = fallback;
                img.src = fallback;
            } else {
                img.hidden = true;
                text.hidden = !fallbackText;
            }
        };
        img.src = currentUrl;
        wrap.append(img);
    }
    wrap.append(text);
    container.append(wrap);
}
function appendIconLabel(container, asset, label, fallbackText = '') {
    appendAssetIcon(container, asset, fallbackText, label);
    const text = document.createElement('span');
    text.textContent = label;
    container.append(text);
}
function replaceIconLabel(container, asset, label, fallbackText = '') {
    container.replaceChildren();
    if (label) appendIconLabel(container, asset, label, fallbackText);
}
function appendType(container, id, iconOnly = false, kind = 'types') {
    if (id === 99) id = 18;
    if (!Number.isInteger(id) || id < 0 || id >= TYPE_KEYS.length) return;
    const badge = document.createElement('span');
    badge.className = 'type-badge type-' + id + (iconOnly ? ' type-icon-only' : '') + (kind === 'tera' ? ' tera-type-badge' : '');
    const label = state.builderCatalog?.types?.find(x => x.type === id)?.label || t('type' + TYPE_KEYS[id]);
    badge.title = label;
    badge.setAttribute('aria-label', label);
    // A textual type abbreviation is the last resort, not a different-looking emoji.
    appendAssetIcon(badge, state.icons?.[kind]?.[id], iconOnly ? label.slice(0,3).toUpperCase() : '', label);
    if (!iconOnly) {
        const text = document.createElement('span');
        text.textContent = label;
        badge.append(text);
    }
    container.append(badge);
}
function renderTypeList(container, ids = [], kind = 'types') {
    container.replaceChildren();
    for (const id of ids) appendType(container, id, false, kind);
}

const ES = /*__TRADE_PORTAL_ES__*/ {};

const EN = /*__TRADE_PORTAL_EN__*/ {};

const t = (key, values = {}) => {
    const table = isSpanish() ? ES : EN;
    let text = table[key] || key;
    for (const [name, value] of Object.entries(values)) {
        text = text.replaceAll(`{${name}}`, value);
    }
    return text;
};

const isSpanish = () => ['Spanish', 'SpanishLatinAmerica', 'es'].includes(state.language);

async function api(path, options = {}) {
    const controller = new AbortController();
    const timeout = setTimeout(() => controller.abort(), options.timeout || 45000);
    try {
        const response = await fetch(path, {
            cache: 'no-store',
            credentials: 'same-origin',
            headers: { 'Content-Type': 'application/json', ...(options.headers || {}) },
            ...options,
            signal: controller.signal,
        });
        const contentType = response.headers.get('content-type') || '';
        const result = contentType.includes('application/json') ? await response.json() : { success: false, error: t('requestFailed') };
        return { ...result, httpStatus: response.status, success: response.ok ? result.success : false };
    } catch {
        return { success: false, networkError: true, error: t('connectionLost') };
    } finally {
        clearTimeout(timeout);
    }
}

async function initLocalization() {
    try {
        const info = await api('/api/bot/localization');
        state.language = info.language || 'English';
    } catch {
        state.language = document.documentElement.lang?.startsWith('es') ? 'Spanish' : 'English';
    }

    document.documentElement.lang = isSpanish() ? 'es' : 'en';
    document.querySelectorAll('[data-i18n]').forEach((node) => {
        node.textContent = t(node.dataset.i18n);
    });
    document.querySelectorAll('[data-i18n-placeholder]').forEach((node) => {
        node.placeholder = t(node.dataset.i18nPlaceholder);
    });
    document.querySelectorAll('[data-i18n-aria]').forEach(node => node.setAttribute('aria-label',t(node.dataset.i18nAria)));
    document.querySelectorAll('[data-i18n-title]').forEach((node) => {
        const label = t(node.dataset.i18nTitle);
        // Use a styled custom tooltip (data-tooltip + ::after in CSS) instead of
        // the browser-native title chip. aria-label keeps it accessible.
        node.removeAttribute('title');
        node.setAttribute('aria-label', label);
        node.setAttribute('data-tooltip', label);
    });
    document.querySelectorAll('[data-builder-move-label]').forEach(node => { node.textContent = t('builderMove', { number: node.dataset.builderMoveLabel }); });
    document.title = t('pageTitle');
    renderSiteGuide();
}

async function initMode() {
    try {
        const info = await api('/api/trade/status');
        const mode = info.gameMode || 'SV';
        state.mode = String(mode || 'SV').toUpperCase();
        applyIconManifest(info.icons);
        applyTradeCapabilities(info.tradeTypes);
    } catch {
        state.mode = 'SV';
    }

    applyRegionTheme();
    updateBuilderVisuals(true);
}

function modeLabel(mode) {
    const labels = { SV: 'modeSV', PLZA: 'modePLZA', SWSH: 'modeSWSH', BDSP: 'modeBDSP',
        LA: 'modeLA', PLA: 'modeLA', LGPE: 'modeLGPE' };
    return labels[mode] ? t(labels[mode]) : mode || t('modeUnknown');
}

function showToast(message, options = {}) {
    const toast = $('toast');
    toast.className = `toast ${options.type || 'info'} ${options.className || ''}`.trim();
    toast.replaceChildren();

    const body = document.createElement('div');
    body.className = 'toast-body';

    if (options.title) {
        const title = document.createElement('strong');
        title.className = 'toast-title';
        title.textContent = options.title;
        body.appendChild(title);
    }

    const text = document.createElement(options.title ? 'p' : 'span');
    text.className = 'toast-message';
    text.textContent = message || options.message || '';
    body.appendChild(text);

    if (Array.isArray(options.items) && options.items.length) {
        const list = document.createElement('ul');
        list.className = 'toast-list';
        for (const item of options.items) {
            const li = document.createElement('li');
            li.textContent = item;
            list.appendChild(li);
        }
        body.appendChild(list);
    }

    toast.appendChild(body);
    toast.hidden = false;
    clearTimeout(showToast.timer);
    showToast.timer = setTimeout(() => { toast.hidden = true; }, options.duration || 4200);
}

function showApiError(result, fallbackKey) {
    if (result?.errorCode === 'pkm_legal') {
        showLegalityToast(result);
        return;
    }

    showToast(translateApiError(result?.error) || t(fallbackKey), { type: 'error' });
}

function translateApiError(message) {
    const text = String(message || '').trim();
    if (!text) return '';

    const normalized = text
        .normalize('NFD')
        .replace(/[\u0300-\u036f]/g, '')
        .toLowerCase();

    if (
        normalized.includes('queue is currently closed') ||
        normalized.includes('cola de trade is currently closed') ||
        normalized.includes('cola de trades is currently closed') ||
        normalized.includes('no trade bots are ready')
    ) {
        return t('queueClosedOrNoBots');
    }

    if (normalized.includes('trade runner is not ready') || normalized.includes('bot de trades aun no esta listo')) {
        return t('tradeRunnerNotReady');
    }

    if (normalized.includes('already have') && normalized.includes('trade') && normalized.includes('queue')) {
        return t('alreadyInQueue');
    }

    if (normalized.includes('queue is full') || normalized.includes('cola de trade esta llena')) {
        return t('queueFull');
    }

    if (normalized.includes('holding an item') || normalized.includes('item that cannot be traded') || normalized.includes('objeto que no se puede intercambiar')) {
        return t('notAllowedItem');
    }

    return text;
}

function showLegalityToast(result) {
    const issues = Array.isArray(result?.issues) ? result.issues : [];
    const translated = issues.map(translateLegalityIssue).filter(Boolean);
    showToast(t('legalToastIntro'), {
        type: 'error',
        className: 'legality-toast',
        title: t('legalToastTitle'),
        items: translated.length ? translated : [t('legalIssueUnknown')],
        duration: 11000,
    });
}

function translateLegalityIssue(issue) {
    const clean = String(issue || '')
        .normalize('NFD')
        .replace(/[\u0300-\u036f]/g, '')
        .replace(/^invalid:\s*/i, '')
        .replace(/^invalido:\s*/i, '')
        .replace(/^invalid\s+/i, '')
        .replace(/^invalido\s+/i, '')
        .trim();
    const lower = clean.toLowerCase();
    const move = clean.match(/move\s*(\d+)/i) || clean.match(/movimiento\s*(\d+)/i);

    if (move && (lower.includes('invalid') || lower.includes('invalido'))) {
        return t('legalMoveInvalid', { slot: move[1] });
    }

    if (lower.includes('unable to match an encounter') || lower.includes('encounter from origin game')) {
        return t('legalEncounterMismatch');
    }

    if (lower.includes('egg name') && lower.includes('language')) {
        return t('legalEggLanguageMismatch');
    }

    if (lower.includes('eggs cannot hold items')) {
        return t('legalEggHeldItem');
    }

    return clean || t('legalIssueUnknown');
}

function setBusy(button, busy) {
    button.disabled = busy;
    button.dataset.originalText ??= button.textContent;
    button.textContent = busy ? t('working') : button.dataset.originalText;
}

function updateSubmitAvailability() {
    const validPreview = Boolean(state.previewToken && Date.now() < state.previewExpires);
    const eligible = !state.tradeTypes || state.tradeTypes.some(option => option.id === state.tradeType && option.available);
    $('submit-button').disabled = !state.authenticated || !state.queueOpen || !eligible || state.submitBusy || state.previewBusy || !validPreview;
    $('preview-button').disabled = !state.authenticated || state.submitBusy || state.previewBusy;
}

function clearPrivateUi() {
    closeChoice();
    updateLeagueCard(null);
    setMenuScreen(true);
    state.authenticated = false;
    state.authEpoch++;
    state.queueVersion++;
    state.queueOpen = false;
    state.composerOpen = false;
    state.tradeType = 'specific';
    state.builderActive = false;
    clearBuilderInputs();
    state.terminalTypingRun++;
    state.terminalSignature = '';
    state.terminalTradeKey = '';
    state.confettiTradeKey = '';
    state.profileRefreshTradeKey = '';
    state.recentFiles = [];
    $('user-name').textContent = '';
    $('user-avatar').removeAttribute('src');
    $('user-avatar').hidden = true;
    $('control-link').hidden = true;
    $('history-link').hidden = true;
    state.history = [];
    $('history-list').replaceChildren();
    $('history-empty').textContent = t('historyLogin');
    $('history-search').value = '';
    document.body?.classList.remove('trade-active', 'trade-authenticated');
    invalidatePreview();
    $('user-actions').hidden = true;
    $('download-widget').hidden = true;
    $('login-panel').hidden = false;
    $('trade-panel').hidden = true;
    $('trade-terminal').hidden = true;
    $('cancel-button').hidden = true;
    $('request-title').textContent = t('requestTitle');
    $('terminal-list').replaceChildren();
    $('terminal-code').textContent = '';
    $('terminal-pokemon').textContent = '';
    $('trade-pokemon-image').removeAttribute('src');
    $('trade-pokemon-image').hidden = true;
    $('trade-message').textContent = '';
    $('trade-position').textContent = '';
    $('showdown-set').value = '';
    $('ignore-autoot').checked = false;
    $('trade-type').value = state.tradeType;
    renderTradeTypeLayout();
    clearPkmFile();
    $('profile-code').textContent = '-';
    $('profile-code').disabled = true;
    $('trade-code-input').value = '';
    $('profile-count').textContent = '-';
    $('profile-last').textContent = '-';
    setTrainerProfile({});
    renderRecentFiles([]);
    toggleDownloads(false);
    toggleCodePopover(false);
    toggleTrainerPopover(false);
    $('session-state').textContent = t('guest');
    updateSubmitAvailability();
}

function expireSession() {
    stopPolling();
    clearPrivateUi();
    showToast(t('sessionExpired'), { type: 'error' });
    startPolling();
}

async function initAuth() {
    stopPolling();
    clearPrivateUi();
    const epoch = state.authEpoch;
    const me = await api('/api/trade/auth/me');
    if (epoch !== state.authEpoch) return;
    state.authenticated = Boolean(me.authenticated);

    $('control-link').hidden = !me.isAdmin;
    $('history-link').hidden = !state.authenticated;
    document.body?.classList.toggle('trade-authenticated', state.authenticated);
    $('login-panel').hidden = state.authenticated;
    $('trade-panel').hidden = !state.authenticated;
    $('user-actions').hidden = !state.authenticated;
    $('download-widget').hidden = !state.authenticated;
    $('session-state').textContent = me.networkError ? t('connectionLost') : state.authenticated ? t('loggedIn') : t('guest');
    if (state.authenticated) {
        $('user-name').textContent = me.user.username;
        if (me.user.avatar) {
            $('user-avatar').src = me.user.avatar;
            $('user-avatar').hidden = false;
        }
        await Promise.all([refreshProfile(), refreshRecentFiles()]);
        if (epoch === state.authEpoch) setBuilderActive(true);
    } else {
        const config = await api('/api/trade/auth/config');
        if (epoch !== state.authEpoch) return;
        $('login-button').disabled = !config.networkError && config.discordConfigured === false;
        $('login-help').textContent = config.discordConfigured === false ? t('loginUnconfigured') : '';
    }
    if (epoch === state.authEpoch) {
        startPolling();
        if (state.historyView && state.authenticated) void loadHistory();
    }
}

async function login() {
    const button = $('login-button');
    setBusy(button, true);
    try {
        const result = await api('/api/trade/auth/login', { method: 'POST', body: '{}' });
        if (!result.success) {
            showToast(result.error || t('loginCouldNotStart'));
            return;
        }

        const popup = window.open(result.url, 'tradedex-discord-login', 'width=520,height=760');
        state.loginPopup = popup;
        if (!popup) window.location.href = result.url;
    } finally {
        setBusy(button, false);
    }
}

async function logout() {
    const result = await api('/api/trade/auth/logout', { method: 'POST', body: '{}' });
    if (!result.success) {
        showToast(result.error || t('requestFailed'), { type: 'error' });
        return; // Don't imply the server invalidated a session when it did not.
    }
    stopPolling();
    clearPrivateUi();
    startPolling();
}

async function refreshProfile() {
    if (!state.authenticated) return;
    const epoch = state.authEpoch;
    const profile = await api('/api/trade/profile');
    if (epoch !== state.authEpoch || !state.authenticated) return;
    if (profile.httpStatus === 401) return expireSession();
    if (!profile.success) {
        showToast(profile.error || t('profileLoadFailed'));
        return;
    }
    updateLeagueCard(profile);
    const code = formatCode(profile.tradeCode);
    $('profile-code').textContent = code || '-';
    $('profile-code').disabled = false;
    $('profile-code').classList.toggle('is-empty', !code);
    $('trade-code-input').value = code;
    $('profile-count').textContent = profile.tradeCount ?? 0;
    setTrainerProfile(profile);
    $('profile-last').textContent = cleanPokemonName(profile.lastTrade) || '-';
}

async function refreshRecentFiles() {
    if (!state.authenticated) return;
    const epoch = state.authEpoch;
    const result = await api('/api/trade/files');
    if (epoch !== state.authEpoch || !state.authenticated) return;
    if (result.httpStatus === 401) return expireSession();
    if (!result.success) return;
    state.recentFiles = Array.isArray(result.files) ? result.files.slice(0, 5) : [];
    if (state.historyView) void loadHistory();
    renderRecentFiles(state.recentFiles);
}

function renderRecentFiles(files) {
    const list = $('download-list');
    const empty = $('download-empty');
    list.replaceChildren();
    empty.hidden = files.length > 0;

    for (const file of files) {
        const item = document.createElement('li');
        item.className = 'download-item';

        const copy = document.createElement('div');
        copy.className = 'download-copy';

        const name = document.createElement('strong');
        name.textContent = cleanPokemonName(file.pokemon) || cleanPokemonName(file.fileName) || t('pokemonLabel');

        const details = document.createElement('span');
        const when = file.receivedAt ? new Date(file.receivedAt) : null;
        const timestamp = when && !Number.isNaN(when.getTime())
            ? when.toLocaleString(isSpanish() ? 'es' : 'en', { dateStyle: 'short', timeStyle: 'short' })
            : '';
        details.textContent = [file.fileName, timestamp].filter(Boolean).join(' / ');

        const link = document.createElement('a');
        link.className = 'download-action';
        link.href = `/api/trade/files/${encodeURIComponent(file.id)}`;
        link.download = file.fileName || 'pokemon.pkm';
        link.setAttribute('aria-label', `${t('downloadFile')} ${name.textContent}`);
        link.title = t('downloadFile');
        link.innerHTML = '<svg viewBox="0 0 24 24" aria-hidden="true"><path d="M12 4v10m0 0 4-4m-4 4-4-4M5 19h14"></path></svg>';

        copy.append(name, details);
        item.append(copy, link);
        list.append(item);
    }
}

function setTrainerProfile(profile) {
    const name = profile.ot || '-';
    const button = $('profile-trainer');
    button.textContent = name;
    button.disabled = !profile.ot;
    button.classList.toggle('is-empty', !profile.ot);

    $('trainer-popover-name').textContent = name;
    $('trainer-popover-tid').textContent = profile.tid ? String(profile.tid) : '-';
    $('trainer-popover-sid').textContent = profile.sid ? String(profile.sid) : '-';
    $('trainer-popover-discord').textContent = profile.username || profile.discordId || '-';
}

function formatCode(value) {
    if (!value) return '';
    const digits = String(value).replace(/\D/g, '').padStart(8, '0').slice(-8);
    return `${digits.slice(0, 4)} ${digits.slice(4)}`;
}

function tradeCodeText(trade) {
    return trade?.pictocodes?.length ? trade.pictocodes.join(' · ') : formatCode(trade?.code);
}

async function copyTradeCode(elementId) {
    const code = $(elementId).textContent.trim();
    if (!code) return;
    try {
        await navigator.clipboard.writeText(code);
        showToast(t('codeCopied'));
    } catch {
        showToast(t('codeCopyFailed'), { type: 'error' });
    }
}

function cleanPokemonName(value) {
    const text = String(value || '').trim();
    if (!text) return '';
    return text.replace(/\s+\([^)]*\.(pk|pb|pa)\d?[^)]*\)$/i, '').trim();
}

function normalizeCodeInput(value) {
    return String(value || '').replace(/\D/g, '').slice(0, 8);
}

function formatCodeInput(value) {
    const digits = normalizeCodeInput(value);
    return digits.length > 4 ? `${digits.slice(0, 4)} ${digits.slice(4)}` : digits;
}

async function saveTradeCode() {
    const digits = normalizeCodeInput($('trade-code-input').value);
    if (digits.length !== 8) {
        showToast(t('invalidTradeCode'));
        $('trade-code-input').focus();
        return;
    }

    const button = $('save-code-button');
    const epoch = state.authEpoch;
    setBusy(button, true);
    try {
        const result = await api('/api/trade/code', {
            method: 'POST',
            body: JSON.stringify({ tradeCode: digits }),
        });

        if (epoch !== state.authEpoch) return;
        if (result.httpStatus === 401) return expireSession();
        if (!result.success) {
            showToast(result.error || t('tradeCodeSaveFailed'));
            return;
        }

        showToast(t('tradeCodeSaved'));
        await refreshProfile();
    } finally {
        setBusy(button, false);
    }
}

async function deleteTradeCode() {
    const button = $('delete-code-button');
    const epoch = state.authEpoch;
    setBusy(button, true);
    try {
        const result = await api('/api/trade/code/delete', { method: 'POST', body: '{}' });
        if (epoch !== state.authEpoch) return;
        if (result.httpStatus === 401) return expireSession();
        if (!result.success) {
            showToast(result.error || t('tradeCodeDeleteFailed'));
            return;
        }

        $('trade-code-input').value = '';
        showToast(t('tradeCodeDeleted'));
        await refreshProfile();
    } finally {
        setBusy(button, false);
    }
}

const tradeTypeLabel = id => ({
    specific: 'tradeTypeSpecific', mystery: 'tradeTypeMystery', mysteryEgg: 'tradeTypeMysteryEgg',
    clone: 'tradeTypeClone', fixOt: 'tradeTypeFixOt', batch: 'tradeTypeBatch'
}[id] || 'tradeTypeSpecific');

function applyTradeCapabilities(options) {
    if (!Array.isArray(options)) return;
    const signature = JSON.stringify(options);
    if (signature === state.tradeTypesSignature) return;
    state.tradeTypesSignature = signature;
    state.tradeTypes = options;
    const select = $('trade-type');
    const before = state.tradeType;
    if (!options.some(option => option.id === before))
        state.tradeType = options.find(option => option.available)?.id || options[0]?.id || 'specific';
    select.replaceChildren(...options.map(option => {
        const node = document.createElement('option');
        node.value = option.id;
        node.textContent = t(tradeTypeLabel(option.id)) + (option.available ? '' : ' · ' + t('tradeTypeUnavailable'));
        return node;
    }));
    select.value = state.tradeType;
    if (state.tradeType !== before) invalidatePreview();
    renderTradeTypeLayout();
    updateSubmitAvailability();
}

function renderTradeTypeLayout() {
    const kind = state.tradeType;
    const specific = kind === 'specific', batch = kind === 'batch';
    const needsSet = specific || batch;
    $('builder-tabs').hidden = !specific;
    $('builder-panel').hidden = !specific || !state.builderActive;
    $('builder-level').disabled = !specific || !state.builderActive;
    $('showdown-field').hidden = !needsSet || (specific && state.builderActive);
    $('pkm-upload-field').hidden = !specific || state.builderActive;
    $('ignore-autoot-field').hidden = !needsSet;
    $('builder-tab').setAttribute('aria-pressed', String(state.builderActive && specific));
    $('advanced-tab').setAttribute('aria-pressed', String(!state.builderActive || !specific));
    $('trade-hint').textContent = tradeHelp(kind);
    syncSelectViews();
    $('showdown-set').placeholder = t(batch ? 'batchPlaceholder' : 'showdownPlaceholder');
    renderTradeKindCards();
    if ($('preview-card').hidden) showDraft();
}

function changeTradeType() {
    const selected = $('trade-type').value;
    state.tradeType = selected || 'specific';
    if (state.tradeType === 'specific') {
        setBuilderActive(true);
        return;
    }
    state.builderActive = false;
    clearPkmFile();
    invalidatePreview();
    renderTradeTypeLayout();
}

function setBuilderActive(active) {
    if (state.tradeType !== 'specific') return;
    state.builderActive = active;
    if (active) {
        setWorkbenchPage('details');
        clearPkmFile();
        void loadBuilderCatalog();
    }
    invalidatePreview();
    renderTradeTypeLayout();
}

function clearBuilderInputs() {
    for (const id of ['pokemon', 'level', 'nature', 'ability', 'item', 'gender', 'tera', 'alpha', 'gmax', 'dynamax', 'scale', 'ball', 'friendship', ...CONTEST_KEYS.map(key => 'contest-' + key), 'move-1', 'move-2', 'move-3', 'move-4', ...STAT_KEYS.flatMap(key => ['iv-' + key, 'ev-' + key, 'special-' + key])])
        $('builder-' + id).value = '';
    $('builder-shiny').checked = false;
    setWorkbenchPage('details');
    updateBuilderVisuals();
}

// One listbox lives outside the clipped game panels. The original options
// remain the source of truth for catalog labels and submitted values.
const selectViews = new Map();
let openChoice = null;

function syncSelectViews() {
    for (const [select, field] of selectViews) {
        field.value = select.selectedOptions[0]?.textContent || '';
        field.disabled = select.disabled;
        if (field.disabled && openChoice?.field === field) closeChoice();
    }
}

function closeChoice() {
    if (!openChoice) return;
    const { field, list } = openChoice;
    field.setAttribute('aria-expanded','false');
    field.removeAttribute('aria-activedescendant');
    list.hidden = true;
    list.replaceChildren();
    openChoice = null;
}

function positionChoice() {
    if (!openChoice) return;
    const { field, list } = openChoice;
    const rect = field.getBoundingClientRect();
    const view = window.visualViewport;
    const left = view?.offsetLeft ?? 0, top = view?.offsetTop ?? 0;
    const right = left + (view?.width ?? document.documentElement.clientWidth);
    const bottom = top + (view?.height ?? window.innerHeight);
    if (!rect.width || rect.bottom < top || rect.top > bottom) return closeChoice();
    const width = Math.min(Math.max(222, rect.width),right - left - 24);
    const below = bottom - rect.bottom - 20, above = rect.top - top - 20;
    const up = below < Math.min(list.scrollHeight + 12,280) && above > below;
    list.dataset.side = up ? 'above' : 'below';
    list.style.width = width + 'px';
    list.style.maxHeight = Math.max(52,Math.min(310,up ? above : below)) + 'px';
    list.style.left = Math.max(left+12,Math.min(rect.left,right-width-12)) + 'px';
    list.style.top = (up ? rect.top - list.offsetHeight - 7 : rect.bottom + 7) + 'px';
}

function choiceSearchKey(value) {
    return value.normalize('NFD').replace(/[\u0300-\u036f]/g,'').toLowerCase().replace(/[\s.()'’\-]/g,'');
}

// Append more on scroll rather than constructing the entire Pokédex on each keystroke.
function appendChoices(through) {
    const { list, entries, selected } = openChoice;
    const rows = document.createDocumentFragment();
    for (let i=list.childElementCount; i<Math.min(entries.length,through); i++) {
        const row = document.createElement('div');
        row.id = 'choice-option-' + i;
        row.dataset.index = String(i);
        row.setAttribute('role','option');
        row.setAttribute('aria-selected',String(i === selected));
        row.setAttribute('aria-posinset',String(i+1));
        row.setAttribute('aria-setsize',String(entries.length));
        row.textContent = entries[i].label;
        rows.append(row);
    }
    list.append(rows);
}

function highlightChoice(index, scroll = true) {
    const menu = openChoice;
    if (!menu || index === menu.index || !menu.entries.length) return;
    const { list, field } = menu;
    index = Math.max(0, Math.min(index, menu.entries.length - 1));
    if (index >= list.childElementCount) appendChoices(index + 48);
    list.children[menu.index]?.classList.remove('highlight');
    const row = list.children[index];
    row.classList.add('highlight');
    field.setAttribute('aria-activedescendant',row.id);
    menu.index = index;
    if (!scroll) return;
    if (row.offsetTop < list.scrollTop + 6) list.scrollTop = row.offsetTop - 6;
    else if (row.offsetTop + row.offsetHeight > list.scrollTop + list.clientHeight - 6)
        list.scrollTop = row.offsetTop + row.offsetHeight - list.clientHeight + 6;
}

function showChoices(field, source, filter = false) {
    if (field.disabled || !field.getClientRects().length) return;
    if (openChoice?.field !== field) closeChoice();
    const list = $('choice-list');
    const editable = !field.readOnly;
    const query = filter ? choiceSearchKey(field.value) : '';
    const entries = [];
    if (editable && field.value && !filter && field.id !== 'builder-pokemon')
        entries.push({value:'',label:t('builderOptional')});
    for (const option of source.options) {
        if (option.disabled || option.hidden) continue;
        // A datalist displays its value and may carry the canonical English
        // spelling in label. A select displays its label and stores an ID.
        const label = editable ? option.value : option.label;
        if (query && !choiceSearchKey(label).includes(query) && !choiceSearchKey(option.label).includes(query)) continue;
        entries.push({label, value:option.value});
    }
    const selected = entries.findIndex(entry => entry.value === (editable ? field.value : source.value));
    openChoice = { field, source, list, entries, selected, index:-1, prefix:'' };
    field.setAttribute('aria-expanded','true');
    field.removeAttribute('aria-activedescendant');
    list.setAttribute('aria-label',field.closest('.field')?.querySelector('.field-label')?.textContent.trim() || t('tradeType'));
    list.replaceChildren();
    list.scrollTop = 0;
    list.hidden = false;
    if (entries.length) appendChoices(Math.max(48, selected+12));
    else {
        const empty = document.createElement('div');
        empty.setAttribute('role','option');
        empty.setAttribute('aria-disabled','true');
        empty.textContent = isSpanish() ? 'Sin resultados' : 'No matches';
        list.append(empty);
    }
    positionChoice();
    highlightChoice(selected < 0 ? 0 : selected);
}

function commitChoice(index) {
    if (!openChoice) return;
    const { field, source, entries } = openChoice;
    const entry = entries[index];
    if (!entry) return;
    closeChoice();
    const target = field.readOnly ? source : field;
    target.value = entry.value;
    if (field.readOnly) syncSelectViews();
    field.focus({preventScroll:true});
    target.dispatchEvent(new Event('input',{bubbles:true}));
    target.dispatchEvent(new Event('change',{bubbles:true}));
}

function choiceKeydown(event, source) {
    if (event.isComposing || event.metaKey || event.ctrlKey) return;
    const field = event.currentTarget;
    const open = openChoice?.field === field;
    const key = event.key;
    if (key === 'Tab') return closeChoice();
    if (open && key === 'Escape') {
        event.preventDefault();
        return closeChoice();
    }
    if (key === 'Enter' || (field.readOnly && key === ' ')) {
        if (!open && !field.readOnly) return;
        event.preventDefault();
        if (open) commitChoice(openChoice.index);
        else showChoices(field,source);
        return;
    }
    if (['ArrowDown','ArrowUp','PageDown','PageUp'].includes(key) || (field.readOnly && ['Home','End'].includes(key))) {
        event.preventDefault();
        if (!open) showChoices(field,source);
        const menu = openChoice;
        if (!menu) return;
        if (!open && key === 'ArrowDown') return;
        const destination = {ArrowDown:menu.index+1,ArrowUp:open ? menu.index-1 : menu.entries.length-1,
            PageDown:menu.index+6,PageUp:menu.index-6,Home:0,End:menu.entries.length-1};
        highlightChoice(destination[key]);
    } else if (field.readOnly && key.length === 1 && !event.altKey) {
        event.preventDefault();
        if (!open) showChoices(field,source);
        const menu = openChoice;
        if (!menu) return;
        menu.prefix = (event.timeStamp - menu.typedAt < 700 ? menu.prefix : '') + choiceSearchKey(key);
        menu.typedAt = event.timeStamp;
        const match = menu.entries.findIndex(item=>choiceSearchKey(item.label).startsWith(menu.prefix));
        if (match !== -1) highlightChoice(match);
    }
}

function setupChoiceMenus() {
    const list = $('choice-list');
    for (const original of document.querySelectorAll('#trade-panel input[list], #trade-panel select')) {
        const source = original.list || original;
        const wrapper = document.createElement('span');
        wrapper.className = 'choice-anchor';
        original.before(wrapper);
        let field = original;
        if (source === original) {
            field = document.createElement('input');
            field.id = original.id + '-picker';
            field.className = 'choice-select';
            field.readOnly = true;
            if (original.hasAttribute('aria-describedby'))
                field.setAttribute('aria-describedby',original.getAttribute('aria-describedby'));
            selectViews.set(original,field);
            original.hidden = true;
            original.addEventListener('change',syncSelectViews);
        } else {
            field.removeAttribute('list');
            field.setAttribute('aria-autocomplete','list');
            field.addEventListener('input',event=>{
                if (document.activeElement === field && event.isTrusted && !event.isComposing) showChoices(field,source,true);
            });
        }
        wrapper.append(field);
        field.autocomplete = 'off';
        field.setAttribute('role','combobox');
        field.setAttribute('aria-controls',list.id);
        field.setAttribute('aria-expanded','false');
        field.addEventListener('click', event => {
            if (openChoice?.field === field && (field.readOnly || event.offsetX > field.clientWidth-32)) closeChoice();
            else showChoices(field,source);
        });
        field.addEventListener('keydown',event=>choiceKeydown(event,source));
        field.addEventListener('blur',()=>{ if (openChoice?.field === field) closeChoice(); });
    }
    syncSelectViews();
    list.addEventListener('mousedown',event=>event.preventDefault());
    list.addEventListener('pointermove',event=>{
        const index = event.target.closest('[data-index]')?.dataset.index;
        if (index !== undefined && event.pointerType !== 'touch') highlightChoice(Number(index),false);
    });
    list.addEventListener('click',event=>{
        const index = event.target.closest('[data-index]')?.dataset.index;
        if (index !== undefined) commitChoice(Number(index));
    });
    list.addEventListener('scroll',()=>{
        if (openChoice && list.scrollTop + list.clientHeight >= list.scrollHeight - 180)
            appendChoices(list.childElementCount+48);
    });
    document.addEventListener('pointerdown',event=>{
        if (openChoice && !list.contains(event.target) && event.target !== openChoice.field) closeChoice();
    },true);
    // The editor may still be settling when the user opens a field.
    if (window.ResizeObserver) new ResizeObserver(positionChoice).observe($('workbench'));
    $('trade-panel').addEventListener('animationend',positionChoice);
    window.addEventListener('resize', positionChoice);
    window.addEventListener('scroll', positionChoice, {passive:true});
    window.visualViewport?.addEventListener('resize',positionChoice);
    window.visualViewport?.addEventListener('scroll',positionChoice);
}

function populateDatalist(id, choices) {
    const list = $(id);
    const fragment = document.createDocumentFragment();
    for (const choice of choices || []) {
        const option = document.createElement('option');
        option.value = choice.label;
        if (choice.label !== choice.value) option.label = choice.value;
        fragment.append(option);
    }
    list.replaceChildren(fragment);
}

async function loadBuilderCatalog() {
    if (state.builderCatalog?.gameMode === state.mode) return state.builderCatalog;
    if (state.builderCatalogPromise) return state.builderCatalogPromise;
    $('builder-status').hidden = false;
    $('builder-status').textContent = t('builderLoading');
    const mode = state.mode;
    state.builderCatalogPromise = (async () => {
        const result = await api('/api/trade/catalog', { timeout: 20000 });
        if (!result.success || !result.catalog) {
            $('builder-status').textContent = result.error || t('builderLoadFailed');
            return null;
        }
        const catalog = result.catalog;
        if (mode !== state.mode || (result.gameMode && result.gameMode !== state.mode)) {
            $('builder-status').textContent = t('builderLoadFailed');
            return null;
        }
        catalog.gameMode = result.gameMode || state.mode;
        applyIconManifest(result.icons);
        state.builderCatalog = catalog;
        populateDatalist('builder-pokemon-list', catalog.pokemon);
        populateDatalist('builder-nature-list', catalog.natures);
        populateDatalist('builder-ability-list', catalog.abilities);
        populateDatalist('builder-item-list', catalog.items);
        populateDatalist('builder-move-list', catalog.moves);
        $('builder-ability-field').hidden = !catalog.abilities?.length;
        $('builder-item-field').hidden = !catalog.items?.length;
        $('builder-alpha-field').hidden = !['LA', 'PLZA'].includes(state.mode);
        $('builder-status').hidden = true;
        const tera = $('builder-tera');
        tera.replaceChildren(new Option(t('builderOptional'), ''), ...(catalog.types || []).filter(choice => choice.type < 19).map(choice => new Option(choice.label, choice.value)));
        $('builder-ball').replaceChildren(new Option(t('builderOptional'), ''), ...(catalog.balls || []).map(choice => new Option(choice.label, choice.value)));
        updateBuilderVisuals(true);
        return catalog;
    })();
    try { return await state.builderCatalogPromise; }
    finally { state.builderCatalogPromise = null; if (state.authenticated && state.builderActive && mode !== state.mode) void loadBuilderCatalog(); }
}

function findBuilderChoice(choices, value) {
    const normalized = String(value || '').trim().toLocaleLowerCase(isSpanish() ? 'es' : 'en');
    if (!normalized) return '';
    return choices?.find(choice => [choice.label, choice.value].some(text => String(text).toLocaleLowerCase(isSpanish() ? 'es' : 'en') === normalized))?.value ?? null;
}

// The number field is the submitted value. A hollow thumb represents a blank
// (automatic) IV, so moving it to zero must explicitly write "0".
function syncIvSlider(key) {
    const field = $('builder-iv-' + key);
    const range = $('iv-slider-' + key);
    const blank = field.value === '';
    range.value = blank ? '0' : field.value;
    range.classList.toggle('is-auto', blank);
    range.setAttribute('aria-valuetext', blank ? t('builderOptional') : range.value);
    range.style.setProperty('--iv-fill', (Number(range.value) / 31 * 100) + '%');
}

function setupIvSlider(key) {
    const range = $('iv-slider-' + key);
    const field = $('builder-iv-' + key);
    const commit = () => {
        if (field.value === range.value) return;
        field.value = range.value;
        field.dispatchEvent(new Event('input', { bubbles:true }));
    };
    range.addEventListener('input', commit);
    range.addEventListener('change', commit);
    // A click or Home key on the initial zero position produces no native input event.
    range.addEventListener('click', commit);
    range.addEventListener('keydown', event => {
        if (event.key === 'Delete' || event.key === 'Backspace') {
            event.preventDefault();
            field.value = '';
            field.dispatchEvent(new Event('input', { bubbles:true }));
        } else if (!field.value && ['Home','ArrowLeft','ArrowDown','PageDown'].includes(event.key)) {
            commit();
        }
    });
}

function labelNumberButtons(field, name) {
    const group = field.closest('.number-control');
    if (!group) return;
    group.querySelector('.step-up').setAttribute('aria-label', name + ' +1');
    group.querySelector('.step-down').setAttribute('aria-label', name + ' −1');
}

function setupNumberControl(field) {
    const group = document.createElement('div');
    group.className = 'number-control';
    field.replaceWith(group);
    group.append(field);
    for (const up of [true, false]) {
        const button = document.createElement('button');
        button.type = 'button';
        button.className = up ? 'step-up' : 'step-down';
        // The native spinbutton already handles Up and Down on a single tab stop.
        button.tabIndex = -1;
        button.setAttribute('aria-controls', field.id);
        const step = () => {
            if (field.disabled || field.hidden) return;
            const previous = field.value;
            if (up) field.stepUp();
            else field.stepDown();
            if (previous !== field.value) field.dispatchEvent(new Event('input', { bubbles:true }));
        };
        let timer, repeated = false;
        const stop = () => clearTimeout(timer);
        button.addEventListener('pointerdown', event => {
            if (!event.isPrimary || event.button !== 0) return;
            button.setPointerCapture(event.pointerId);
            repeated = false;
            timer = setTimeout(function repeat() {
                repeated = true;
                step();
                timer = setTimeout(repeat, 85);
            }, 400);
        });
        button.addEventListener('lostpointercapture', stop);
        button.addEventListener('pointercancel', stop);
        button.addEventListener('pointerup', stop);
        button.addEventListener('click', event => {
            if (!repeated || event.detail === 0) step();
        });
        group.append(button);
    }
    labelNumberButtons(field, field.getAttribute('aria-label') || field.labels[0]?.textContent.trim() || '');
}

function updateBuilderVisuals(refreshChoices = false) {
    const catalog = state.builderCatalog;
    const species = selectedChoice(catalog?.pokemon, $('builder-pokemon').value);
    const genderSelect = $('builder-gender');
    const currentGender = genderSelect.value;
    const genders = species?.genders || [];
    const signature = genders.join(',');
    if (genderSelect.dataset.signature !== signature || refreshChoices) {
        genderSelect.dataset.signature = signature;
        const options = [new Option(t('builderOptional'), '')];
        for (const gender of genders) options.push(new Option(genderLabel(gender), String(gender)));
        genderSelect.replaceChildren(...options);
        genderSelect.value = genders.length === 1 ? String(genders[0]) : genders.includes(Number(currentGender)) && currentGender !== '' ? currentGender : '';
    }
    genderSelect.disabled = genders.length < 2;
    const abilities = catalog?.abilities || [];
    const allowed = species?.abilities ? abilities.filter(choice => species.abilities.includes(choice.value)) : abilities;
    const abilityField = $('builder-ability');
    if (refreshChoices || abilityField.dataset.species !== (species?.value || '')) {
        abilityField.dataset.species = species?.value || '';
        populateDatalist('builder-ability-list', allowed);
        if (abilityField.value && !selectedChoice(allowed, abilityField.value)) abilityField.value = '';
    }
    $('builder-ability-field').hidden = !allowed.length;
    $('builder-item-field').hidden = !catalog?.items?.length;
    $('builder-alpha-field').hidden = !['LA','PLZA'].includes(state.mode);
    $('builder-tera-field').hidden = state.mode !== 'SV';
    $('builder-tera').disabled = state.mode !== 'SV';
    $('builder-gmax-field').hidden = state.mode !== 'SWSH';
    $('builder-dynamax-field').hidden = state.mode !== 'SWSH';
    $('builder-scale-field').hidden = !['SV','PLZA'].includes(state.mode);
    $('builder-contest').hidden = state.mode !== 'BDSP';
    $('builder-ball-field').hidden = !catalog?.balls?.length;
    const special = specialTraining();
    $('builder-dex').textContent = species?.species ? '#' + String(species.species).padStart(4, '0') : '—';
    $('portrait-dex').textContent = species?.species ? String(species.species).padStart(4, '0') : '0000';
    $('builder-name').textContent = species?.label || t('builderChoosePokemon');
    renderTypeList($('builder-types'), species?.types);
    const sprite = species?.sprites?.find(item => String(item.gender) === genderSelect.value) || species?.sprites?.[0];
    const shiny = $('builder-shiny').checked;
    const url = sprite?.[shiny ? 'shiny' : 'normal'];
    $('sample-art').hidden = !!species;
    const image = $('builder-image');
    if (url && image.dataset.url !== url) {
        image.dataset.url = url;
        image.src = url;
        image.hidden = false;
    } else if (!url) {
        image.removeAttribute('src');
        image.dataset.url = '';
        image.hidden = true;
    }
    $('builder-image-shiny').hidden = !shiny || !species;
    $('builder-image-shiny').replaceChildren();
    if (shiny && species) appendAssetIcon($('builder-image-shiny'),state.icons?.shiny,'★',t('previewShiny'));
    STAT_KEYS.forEach((key, i) => {
        const base = species?.baseStats?.[i];
        $('builder-base-' + key).textContent = base ?? '—';
        syncIvSlider(key);
        const ev = $('builder-ev-' + key);
        ev.hidden = !hasEVs();
        ev.disabled = !hasEVs();
        const extra = $('builder-special-' + key);
        extra.hidden = !special;
        extra.disabled = !special;
        if (special) {
            extra.max = String(special.max);
            const label = t('stat'+STAT_NAMES[i]) + ' ' + t(special.label);
            extra.setAttribute('aria-label',label);
            labelNumberButtons(extra, label);
        }
    });
    $('builder-ev-head').hidden = !hasEVs();
    $('builder-ev-budget').hidden = !hasEVs();
    $('builder-special-head').hidden = !special;
    $('builder-special-head').textContent = special ? t(special.label) : '';
    $('builder-max-training').hidden = !special;
    $('builder-no-ev').hidden = true;
    $('training-hint').textContent = t(special?.key === 'effort' ? 'builderEffortHint' : special?.key === 'awakening' ? 'builderAwakeningHint' : 'builderStatsHint');
    const total = STAT_KEYS.reduce((sum, key) => sum + (Number($('builder-ev-' + key).value) || 0), 0);
    $('builder-ev-total').textContent = total + ' / 510';
    $('builder-ev-bar').style.width = Math.min(100, Math.max(0, total / 510 * 100)) + '%';
    $('builder-ev-budget').classList.toggle('over-budget', total > 510);
    let count = 0;
    for (let i = 1; i <= 4; i++) {
        const move = selectedChoice(catalog?.moves, $('builder-move-' + i).value);
        if (move) count++;
        const container = $('builder-move-icon-' + i);
        container.replaceChildren();
        if (move) appendType(container, move.type, true);
    }
    $('builder-move-count').textContent = count + ' / 4';
    const tera = selectedChoice(catalog?.types, $('builder-tera').value);
    $('builder-tera-icon').replaceChildren();
    if (tera) appendType($('builder-tera-icon'), tera.type, true, 'tera');
    $('draft-level').textContent = $('builder-level').value ? t('previewLevel') + ' ' + $('builder-level').value : t('builderOptional');
    const gender = genderSelect.value === '' ? null : Number(genderSelect.value);
    $('builder-gender-icon').replaceChildren();
    if (gender !== null) appendAssetIcon($('builder-gender-icon'),state.icons?.gender?.[gender],genderIcon(gender),genderLabel(gender));
    replaceIconLabel($('draft-gender'),state.icons?.gender?.[gender],gender === null ? '' : genderLabel(gender),gender === null ? '' : genderIcon(gender));
    const draftSpecial = $('draft-special');
    draftSpecial.replaceChildren();
    if (shiny) appendIconLabel(draftSpecial,state.icons?.shiny,t('previewShiny'),'★');
    if (state.mode === 'SV' && tera) appendType(draftSpecial,tera.type,false,'tera');
    if (['LA','PLZA'].includes(state.mode) && $('builder-alpha').value === 'yes')
        appendIconLabel(draftSpecial,state.icons?.alpha,t('builderAlpha'));
    if (state.mode === 'SWSH' && $('builder-gmax').value === 'yes')
        appendIconLabel(draftSpecial,state.icons?.gigantamax,t('builderGmax'));
    const ball = selectedChoice(catalog?.balls,$('builder-ball').value);
    // A generic Poké Ball identifies the field, but Auto does not promise a particular capture Ball.
    $('builder-ball-label-icon').replaceChildren();
    appendAssetIcon($('builder-ball-label-icon'),ballAsset(4),'◉',t('builderBall'));
    $('builder-ball-icon').replaceChildren();
    if (ball) appendAssetIcon($('builder-ball-icon'),ballAsset(ball.type),'◉',ball.label);
    $('draft-ball-row').hidden = !species || !catalog?.balls?.length;
    replaceIconLabel($('draft-ball'),ballAsset(ball?.type),ball?.label || t('builderOptional'),ball ? '◉' : '');
    $('draft-nature').textContent = $('builder-nature').value || '—';
    $('draft-ability-row').hidden = !allowed.length;
    $('draft-ability').textContent = $('builder-ability').value || '—';
    $('draft-item-row').hidden = !catalog?.items?.length;
    $('draft-item').textContent = $('builder-item').value || '—';
    $('draft-moves').textContent = count + ' / 4';
    $('draft-state').textContent = t('draftUnverified');
    syncSelectViews();
}

function setBuilderStats(maximizeIvs = false) {
    for (const key of STAT_KEYS) {
        $('builder-iv-' + key).value = maximizeIvs ? '31' : '';
        if (!maximizeIvs) { $('builder-ev-' + key).value = ''; $('builder-special-' + key).value = ''; }
    }
    invalidatePreview();
    updateBuilderVisuals();
}

function maximizeTraining() {
    const special = specialTraining();
    if (!special) return;
    for (const key of STAT_KEYS) $('builder-special-'+key).value=String(special.max);
    invalidatePreview(); updateBuilderVisuals();
}
function readNumberField(id, max) {
    const raw = String($(id).value || '').trim();
    if (!raw) return '';
    const n = Number(raw);
    return Number.isInteger(n) && n >= 0 && n <= max ? String(n) : null;
}

function readBuilderStats(prefix, limit) {
    const entries = STAT_KEYS.map((key, i) => {
        const raw = String($('builder-' + prefix + '-' + key).value || '').trim();
        const value = raw === '' ? null : Number(raw);
        return { name: STAT_NAMES[i], value, bad: raw !== '' && (!Number.isInteger(value) || value < 0 || value > limit) };
    });
    if (entries.some(entry => entry.bad)) return null;
    return entries;
}

function buildShowdownSet() {
    const catalog = state.builderCatalog;
    const choice = selectedChoice(catalog?.pokemon, $('builder-pokemon').value);
    if (!choice) {
        setWorkbenchPage('details'); showInlineTradeError(null, 'builderChoosePokemon');
        return null;
    }
    const levelText = $('builder-level').value.trim();
    const level = Number(levelText);
    if (levelText && (!Number.isInteger(level) || level < 1 || level > 100)) {
        setWorkbenchPage('details'); showInlineTradeError(null, 'builderLevelInvalid');
        return null;
    }
    const gender = $('builder-gender').value;
    if (gender !== '' && (!['0','1','2'].includes(gender) || (choice.genders && !choice.genders.includes(Number(gender))))) {
        setWorkbenchPage('details'); showInlineTradeError(null, 'builderGenderInvalid');
        return null;
    }
    const nature = findBuilderChoice(catalog.natures, $('builder-nature').value);
    const allowedAbilities = choice.abilities ? catalog.abilities?.filter(option => choice.abilities.includes(option.value)) : catalog.abilities;
    const ability = findBuilderChoice(allowedAbilities, allowedAbilities?.length ? $('builder-ability').value : '');
    const item = findBuilderChoice(catalog.items, catalog.items?.length ? $('builder-item').value : '');
    const tera = state.mode === 'SV' ? findBuilderChoice(catalog.types, $('builder-tera').value) : '';
    const moves = [1,2,3,4].map(i => findBuilderChoice(catalog.moves, $('builder-move-' + i).value));
    if ([nature, ability, item, tera, ...moves].some(value => value === null)) {
        showInlineTradeError(null, 'builderChooseOption');
        return null;
    }
    const selectedMoves = moves.filter(Boolean);
    if (new Set(selectedMoves).size !== selectedMoves.length) {
        setWorkbenchPage('moves'); showInlineTradeError(null, 'builderDuplicateMoves');
        return null;
    }
    const ivs = readBuilderStats('iv', 31);
    const evs = hasEVs() ? readBuilderStats('ev', 252) : [];
    if (!ivs || !evs || evs.reduce((sum, entry) => sum + (entry.value || 0), 0) > 510) {
        setWorkbenchPage('training'); showInlineTradeError(null, !ivs ? 'builderIvInvalid' : 'builderEvInvalid');
        return null;
    }
    const special = specialTraining();
    const specialValues = special ? readBuilderStats('special',special.max) : [];
    if (!specialValues) { setWorkbenchPage('training'); showInlineTradeError(null,'builderTrainingInvalid'); return null; }
    const ballot = findBuilderChoice(catalog.balls, catalog.balls?.length ? $('builder-ball').value : '');
    const friendship = readNumberField('builder-friendship',255);
    const dynamax = state.mode === 'SWSH' ? readNumberField('builder-dynamax',10) : '';
    const scale = ['SV','PLZA'].includes(state.mode) ? readNumberField('builder-scale',255) : '';
    const alpha = ['LA','PLZA'].includes(state.mode) ? $('builder-alpha').value : '';
    const gmax = state.mode === 'SWSH' ? $('builder-gmax').value : '';
    const contest = state.mode === 'BDSP' ? CONTEST_KEYS.map(key=>({name:key[0].toUpperCase()+key.slice(1),value:readNumberField('builder-contest-'+key,255)})) : [];
    if ([ballot,friendship,dynamax,scale,...contest.map(x=>x.value)].some(value=>value===null) || !['','yes','no'].includes(alpha) || !['','yes','no'].includes(gmax)) {
        setWorkbenchPage('game'); showInlineTradeError(null,'builderGameInvalid'); return null;
    }
    const fields = (entries) => entries.filter(entry => entry.value !== null).map(entry => entry.value + ' ' + entry.name).join(' / ');
    const lines = [choice.value + (gender === '0' ? ' (M)' : gender === '1' ? ' (F)' : '') + (item ? ' @ ' + item : '')];
    if (ability) lines.push('Ability: ' + ability);
    if (levelText) lines.push('Level: ' + level);
    if ($('builder-shiny').checked) lines.push('Shiny: Yes');
    if (alpha) lines.push('Alpha: ' + (alpha === 'yes' ? 'Yes' : 'No'));
    if (gmax) lines.push('Gigantamax: ' + (gmax === 'yes' ? 'Yes' : 'No'));
    if (dynamax) lines.push('Dynamax Level: ' + dynamax);
    if (scale) lines.push('Portal Scale: ' + scale);
    if (ballot) lines.push('Capture Ball: ' + ballot);
    if (friendship) lines.push('Portal Friendship: ' + friendship);
    if (special && fields(specialValues)) lines.push(special.command + ': ' + fields(specialValues));
    const contestText = contest.filter(x=>x.value!=='').map(x=>x.value+' '+x.name).join(' / ');
    if (contestText) lines.push('Contest Stats: ' + contestText);
    if (tera) lines.push('Tera Type: ' + tera);
    if (fields(evs)) lines.push('EVs: ' + fields(evs));
    if (fields(ivs)) lines.push('IVs: ' + fields(ivs));
    if (nature) lines.push(nature + ' Nature');
    for (const move of selectedMoves) lines.push('- ' + move);
    return lines.join('\n');
}

function exportBuilderSet() {
    const showdown = buildShowdownSet();
    if (!showdown) return;
    $('showdown-set').value = showdown;
    setBuilderActive(false);
    $('showdown-set').focus();
}

function invalidatePreview() {
    state.previewGeneration++;
    state.previewToken = '';
    state.previewExpires = 0;
    clearTimeout(state.previewTimer);
    $('preview-card').hidden = true;
    $('preview-image').removeAttribute('src');
    showDraft();
    $('trade-form-error').replaceChildren();
    $('trade-form-error').hidden = true;
    updateSubmitAvailability();
}

function tradePayload() {
    const specific = state.tradeType === 'specific', batch = state.tradeType === 'batch';
    const set = specific && state.builderActive ? buildShowdownSet() :
        (specific || batch) ? $('showdown-set').value.trim() : '';
    if (set === null) return null;
    return {
        tradeType: state.tradeType,
        showdownSet: set,
        trainerName: '',
        ignoreAutoOT: (specific || batch) && $('ignore-autoot').checked,
        pkmFileName: specific && !state.builderActive ? state.pkmFile?.name || '' : '',
        pkmFileBase64: specific && !state.builderActive ? state.pkmFile?.base64 || '' : '',
        previewToken: state.previewToken,
    };
}

function showInlineTradeError(result, fallbackKey) {
    const error = $('trade-form-error');
    error.replaceChildren();
    const message = document.createElement('p');
    message.textContent = (result?.batchIndex ? t('batchEntryFailed', { index: result.batchIndex }) + ' ' : '') + (translateApiError(result?.error) || t(fallbackKey));
    error.append(message);
    if (Array.isArray(result?.issues) && result.issues.length) {
        const list = document.createElement('ul');
        for (const issue of result.issues) {
            const li = document.createElement('li');
            li.textContent = translateLegalityIssue(issue);
            list.append(li);
        }
        error.append(list);
    }
    error.hidden = false;
}

function renderPreview(result) {
    applyIconManifest(result.icons);
    const items = Array.isArray(result.requested) ? result.requested : [result];
    const first = items[0];
    const kind = result.tradeType || state.tradeType;
    $('preview-verification').textContent = t(kind === 'batch' ? 'previewBatchReady' :
        result.mystery ? 'mysteryReady' : items.length ? 'previewReady' : 'requestReady');
    $('preview-name').textContent = result.pokemon || first?.pokemon || t(tradeTypeLabel(kind));
    $('preview-flags').replaceChildren();
    if (first?.shiny) appendIconLabel($('preview-flags'),first.squareShiny ? state.icons?.squareShiny : state.icons?.shiny,t('previewShiny'),first.squareShiny ? '◼' : '★');
    if (first?.egg) appendIconLabel($('preview-flags'),null,t('previewEgg'));
    const image = $('preview-image');
    if (first?.spriteUrl) image.src = first.spriteUrl;
    else image.removeAttribute('src');
    image.hidden = !first?.spriteUrl;
    $('preview-details').hidden = !first;
    $('preview-level').textContent = String(first?.level ?? '-');
    $('preview-nature').textContent = first?.nature || '-';
    $('preview-ability-row').hidden = ['LA','LGPE','PLZA'].includes(state.mode);
    $('preview-ability').textContent = first?.ability || '-';
    $('preview-item-row').hidden = ['LA','LGPE'].includes(state.mode);
    $('preview-item').textContent = first?.item || '-';
    renderTypeList($('preview-types'), first?.types);
    $('preview-gender-row').hidden = first?.gender === undefined;
    replaceIconLabel($('preview-gender'),state.icons?.gender?.[first?.gender],first?.gender === undefined ? '—' : genderLabel(first.gender),first?.gender === undefined ? '' : genderIcon(first.gender));
    $('preview-tera-row').hidden = !Number.isInteger(first?.teraType);
    renderTypeList($('preview-tera'), Number.isInteger(first?.teraType) ? [first.teraType] : [], 'tera');
    const captureBall = previewBall(first);
    $('preview-ball-row').hidden = !captureBall;
    replaceIconLabel($('preview-ball'),captureBall?.asset,captureBall?.label || '',captureBall ? '◉' : '');
    const moves = $('preview-moves');
    moves.replaceChildren();
    for (const [index, move] of (first?.moves || []).entries()) {
        const row = document.createElement('span');
        row.className = 'preview-move';
        appendType(row, first.moveTypes?.[index], true);
        const text = document.createElement('span');
        text.textContent = move;
        row.append(text);
        if (first?.movePlus?.[index]) appendAssetIcon(row,state.icons?.plusMove,'+',t('builderPlusMove'));
        moves.append(row);
    }
    if (!first?.moves?.length) moves.textContent = '—';
    const stats = $('preview-stats');
    stats.replaceChildren();
    $('preview-stat-row').hidden = !first?.ivs?.length;
    const secondary = Array.isArray(first?.effort) ? {values:first.effort,label:t('builderEffort')} :
        Array.isArray(first?.awakening) ? {values:first.awakening,label:t('builderAwakening')} :
        Array.isArray(first?.evs) ? {values:first.evs,label:'EV'} : null;
    if (first?.ivs?.length) STAT_NAMES.forEach((name, i) => {
        const cell = document.createElement('span');
        cell.className = 'preview-stat';
        const heading = document.createElement('small');
        heading.textContent = t('stat' + name);
        const value = document.createElement('strong');
        value.textContent = String(first.ivs[i] ?? '—') + ' IV' + (secondary ? ' / ' + secondary.values[i] + ' ' + secondary.label : '');
        cell.append(heading, value);
        stats.append(cell);
    });
    const list = $('preview-batch-list');
    list.replaceChildren();
    list.hidden = items.length <= 1;
    if (items.length > 1) {
        for (const [index, item] of items.entries()) {
            const row = document.createElement('li'); row.className = 'preview-batch-item';
            if (item.spriteUrl) {
                const sprite = document.createElement('img'); sprite.src = item.spriteUrl; sprite.alt = ''; row.append(sprite);
            }
            const text = document.createElement('div');
            const name = document.createElement('strong'); name.textContent = `${index + 1}. ${item.pokemon}`;
            const details = document.createElement('p'); details.className = 'help-text';
            details.textContent = [`${t('previewLevel')} ${item.level}`, item.nature, item.ability, item.shiny ? t('previewShiny') : ''].filter(Boolean).join(' · ');
            text.append(name,details);
            const captureBall = previewBall(item);
            if (captureBall) {
                const ballBadge = document.createElement('span'); ballBadge.className = 'preview-batch-ball';
                appendIconLabel(ballBadge,captureBall.asset,captureBall.label,'◉');
                text.append(ballBadge);
            }
            row.append(text); list.append(row);
        }
    }
    const game = $('preview-game-details');
    game.replaceChildren();
    const addTrait = (label,value,asset) => {
        if (value === null || value === undefined || value === '') return;
        const cell = document.createElement('span'); cell.className='preview-trait';
        const key = document.createElement('small'); key.textContent=t(label);
        const val = document.createElement('strong'); appendIconLabel(val,asset,String(value));
        cell.append(key,val); game.append(cell);
    };
    addTrait('builderAlpha',typeof first?.alpha === 'boolean' ? t(first.alpha ? 'featureYes' : 'featureNo') : null,first?.alpha ? state.icons?.alpha : null);
    addTrait('builderGmax',typeof first?.gigantamax === 'boolean' ? t(first.gigantamax ? 'featureYes' : 'featureNo') : null,first?.gigantamax ? state.icons?.gigantamax : null);
    addTrait('builderDynamax',first?.dynamaxLevel);
    addTrait('builderScale',first?.scale);
    addTrait('builderFriendship',first?.friendship);
    if (Array.isArray(first?.contest)) CONTEST_KEYS.forEach((key,i) => addTrait('contest'+key[0].toUpperCase()+key.slice(1),first.contest[i]));
    $('preview-game-row').hidden = !first || ![first.alpha,first.gigantamax,first.dynamaxLevel,first.scale,first.friendship,first.contest].some(value=>value!==null && value!==undefined && value!=='');
    $('draft-card').hidden = true;
    $('draft-placeholder').hidden = true;
    $('preview-card').hidden = false;
}

async function previewTrade() {
    if (!state.authenticated || state.previewBusy || state.submitBusy) return;
    const payload = tradePayload();
    if (!payload) return;
    if (['specific', 'batch'].includes(state.tradeType) && !payload.showdownSet && !payload.pkmFileBase64) {
        showInlineTradeError(null, 'pasteShowdownOrFileFirst');
        if (!state.builderActive) $('showdown-set').focus();
        return;
    }
    invalidatePreview();
    const generation = state.previewGeneration;
    const epoch = state.authEpoch;
    const button = $('preview-button');
    state.previewBusy = true;
    setBusy(button, true);
    updateSubmitAvailability();
    try {
        const result = await api('/api/trade/preview', { method: 'POST', body: JSON.stringify({ ...payload, previewToken: '' }), timeout: payload.tradeType === 'batch' ? 420000 : 60000 });
        if (epoch !== state.authEpoch || generation !== state.previewGeneration) return;
        if (result.httpStatus === 401) return expireSession();
        if (!result.success) {
            showInlineTradeError(result, 'previewFailed');
            return;
        }
        state.previewToken = result.previewToken;
        state.previewExpires = Date.now() + (result.expiresInSeconds || 300) * 1000;
        renderPreview(result);
        state.previewTimer = setTimeout(() => {
            if (generation !== state.previewGeneration) return;
            invalidatePreview();
            showInlineTradeError(null, 'previewExpired');
        }, Math.max(0, state.previewExpires - Date.now()));
    } finally {
        state.previewBusy = false;
        setBusy(button, false);
        updateSubmitAvailability();
    }
}

async function submitTrade(event) {
    event.preventDefault();
    if (!state.authenticated || !state.queueOpen || state.submitBusy || (state.tradeTypes && !state.tradeTypes.some(option => option.id === state.tradeType && option.available))) return;
    if (!state.previewToken || Date.now() >= state.previewExpires) {
        showInlineTradeError(null, 'previewFirst');
        return;
    }
    const payload = tradePayload();
    if (!payload) return;
    const button = $('submit-button');
    const epoch = state.authEpoch;
    state.queueVersion++;
    state.submitBusy = true;
    setBusy(button, true);
    updateSubmitAvailability();
    try {
        const result = await api('/api/trade/submit', { method: 'POST', body: JSON.stringify(payload), timeout: payload.tradeType === 'batch' ? 420000 : 60000 });
        if (epoch !== state.authEpoch) return;
        state.queueVersion++;
        if (result.httpStatus === 401) return expireSession();
        if (!result.success) {
            if (result.errorCode === 'preview_expired') invalidatePreview();
            showInlineTradeError(result, 'tradeQueueFailed');
            return;
        }
        showToast(t('tradeAdded'));
        state.composerOpen = false;
        invalidatePreview();
        renderQueue(result);
        await refreshProfile();
    } finally {
        state.submitBusy = false;
        setBusy(button, false);
        updateSubmitAvailability();
        void pollQueue();
    }
}

async function handlePkmFileChange(event) {
    const epoch = state.authEpoch;
    invalidatePreview();
    const file = event.target.files?.[0];
    if (!file) {
        clearPkmFile();
        return;
    }

    if (file.size > 4096) {
        showToast(t('fileTooLarge'));
        clearPkmFile();
        return;
    }

    try {
        const buffer = await file.arrayBuffer();
        if (epoch !== state.authEpoch || $('pkm-file').files?.[0] !== file) return;
        const bytes = new Uint8Array(buffer);
        let binary = '';
        for (const byte of bytes) {
            binary += String.fromCharCode(byte);
        }

        state.pkmFile = {
            name: file.name,
            base64: btoa(binary),
        };
        $('pkm-file-label').textContent = t('fileSelected', { name: file.name });
        $('clear-file-button').hidden = false;
    } catch {
        showToast(t('fileReadFailed'));
        clearPkmFile();
    }
}

function clearPkmFile() {
    invalidatePreview();
    state.pkmFile = null;
    $('pkm-file').value = '';
    $('pkm-file-label').textContent = t('pkhexHelp');
    $('clear-file-button').hidden = true;
}

async function cancelTrade() {
    const epoch = state.authEpoch;
    state.queueVersion++;
    const button = $('cancel-button');
    button.disabled = true;
    try {
        const result = await api('/api/trade/cancel', { method: 'POST', body: '{}' });
        if (epoch !== state.authEpoch) return;
        state.queueVersion++;
        if (result.httpStatus === 401) return expireSession();
        if (!result.success) {
            showToast(result.error || t('cancelFailed'));
            return;
        }
        showToast(result.pending ? t('cancelRequested') : result.message || t('tradeCancelled'));
    } finally {
        button.disabled = false;
        void pollQueue();
    }
}

async function pollQueue() {
    if (state.queueInFlight) return;
    state.queueInFlight = true;
    const epoch = state.authEpoch;
    const version = state.queueVersion;
    try {
        const result = await api(state.authenticated ? '/api/trade/queue' : '/api/trade/status', { timeout: 12000 });
        if (epoch !== state.authEpoch || version !== state.queueVersion) return;
        if (result.httpStatus === 401 && state.authenticated) return expireSession();
        $('hero-ready-label').textContent = result.success && result.ready !== false ? t('onlineLabel') : t('unavailable');
        $('hero-ready-dot').classList.toggle('offline', !result.success || result.ready === false);
        if (result.success) applyTradeCapabilities(result.tradeTypes);
        if (result.success && result.gameMode && String(result.gameMode).toUpperCase() !== state.mode) {
            state.mode = String(result.gameMode).toUpperCase();
            state.builderCatalog = null;
            applyRegionTheme();
            if (state.mode === 'SWSH' && state.authenticated) void refreshProfile();
            clearBuilderInputs();
            invalidatePreview();
            if (state.builderActive) void loadBuilderCatalog();
        }
        if (state.authenticated) {
            renderQueue(result);
            if (result.success) await maybeRefreshProfileAfterCompletedTrade(result.activeTrade);
        } else {
            state.queueOpen = Boolean(result.success && result.queueOpen);
            $('queue-state').textContent = result.networkError ? t('connectionLost') :
                !result.success || result.ready === false ? t('unavailable') : result.queueOpen ? t('open') : t('closed');
            updateSubmitAvailability();
        }
    } finally {
        state.queueInFlight = false;
    }
}

function renderQueue(result) {
    if (!result.success) {
        state.queueOpen = false;
        $('queue-state').textContent = result.networkError ? t('connectionLost') : t('unavailable');
        $('trade-message').textContent = result.networkError ? t('connectionLost') : t('unavailable');
        $('trade-message').hidden = false;
        updateSubmitAvailability();
        return;
    }

    state.queueOpen = Boolean(result.queueOpen);
    updateSubmitAvailability();
    $('queue-state').textContent = result.queueOpen ? t('open') : t('closed');
    const trade = result.activeTrade;
    renderPrimaryTradePanel(trade);

    const stateKey = getEffectiveTradeState(trade);
    $('cancel-button').hidden = !trade || ['finished', 'cancelled'].includes(stateKey);

    if (!trade) {
        document.body?.classList.remove('trade-active');
        return;
    }

    const image = $('trade-pokemon-image');
    if (trade.spriteUrl) {
        image.src = trade.spriteUrl;
        image.hidden = false;
    } else {
        image.hidden = true;
    }
    document.body?.classList.toggle('trade-active', !['finished', 'cancelled'].includes(stateKey));
    $('trade-message').textContent = '';
    $('trade-message').hidden = true;

    const inQueue = Boolean(trade.inQueue) && stateKey === 'queued';
    const position = trade.position > 0 ? trade.position : 1;
    const total = trade.total > 0 ? trade.total : position;
    const pct = getTradeProgressPercent(trade, stateKey, inQueue, position, total);
    $('queue-progress').style.width = `${pct}%`;
    $('trade-position').textContent = getTradeProgressText(trade, stateKey, inQueue, position, total);
}

function renderPrimaryTradePanel(trade) {
    const stateKey = trade ? getEffectiveTradeState(trade) : null;
    const done = ['finished', 'cancelled'].includes(stateKey);
    const showTerminal = state.authenticated && trade && (!done || !state.composerOpen);
    const showComposer = state.authenticated && (!trade || (done && state.composerOpen));

    $('login-panel').hidden = state.authenticated;
    $('trade-panel').hidden = !showComposer;
    $('trade-terminal').hidden = !showTerminal;
    $('request-title').textContent = showTerminal ? t('terminalTitle') : t('requestTitle');

    if (!showTerminal) return;

    applyStateBadge($('terminal-state'), stateKey);
    $('terminal-pokemon').textContent = cleanPokemonName(trade.pokemon) || t('pokemonLabel');
    $('terminal-code').textContent = tradeCodeText(trade);
    $('terminal-code-label').textContent = t(trade.pictocodes?.length ? 'pictocodeLabel' : 'linkCode');
    $('new-trade-button').hidden = !done;
    renderTerminal(trade);
    maybeCelebrateTrade(trade, stateKey);
}

function applyStateBadge(element, stateKey) {
    element.textContent = t(stateKey);
    element.className = `state-badge state-${stateKey}`;
}

async function maybeRefreshProfileAfterCompletedTrade(trade) {
    if (!trade) return;

    const stateKey = getEffectiveTradeState(trade);
    if (stateKey !== 'finished') return;

    const tradeKey = getTradeKey(trade);
    if (!tradeKey || state.profileRefreshTradeKey === tradeKey) return;

    state.profileRefreshTradeKey = tradeKey;
    await Promise.all([refreshProfile(), refreshRecentFiles()]);
    scheduleProfileRefreshRetry(tradeKey, 1500);
    scheduleProfileRefreshRetry(tradeKey, 4000);
}

function scheduleProfileRefreshRetry(tradeKey, delayMs) {
    window.setTimeout(async () => {
        if (!state.authenticated || state.profileRefreshTradeKey !== tradeKey) return;
        await Promise.all([refreshProfile(), refreshRecentFiles()]);
    }, delayMs);
}

function getTradeKey(trade) {
    return `${trade?.uniqueTradeId || trade?.UniqueTradeId || cleanPokemonName(trade?.pokemon) || ''}:${tradeCodeText(trade)}`;
}

function normalizeTradeState(value) {
    const text = String(value || 'queued').toLowerCase();
    if (text.includes('partner') || text.includes('found')) return 'partner';
    if (text.includes('search')) return 'searching';
    if (text.includes('initial') || text.includes('prepar')) return 'initializing';
    if (text.includes('process')) return 'processing';
    if (text.includes('finish') || text.includes('complete')) return 'finished';
    if (text.includes('cancel')) return 'cancelled';
    return 'queued';
}

function getEffectiveTradeState(trade) {
    if (!trade) return 'queued';
    const raw = normalizeTradeState(trade.state);
    if (trade.inQueue && ['queued', 'processing'].includes(raw) && !hasLiveBotUpdate(trade)) {
        return 'queued';
    }
    return raw;
}

function hasLiveBotUpdate(trade) {
    const raw = normalizeTradeState(trade?.state);
    const message = String(trade?.message || '');
    return ['initializing', 'searching', 'partner'].includes(raw)
        || isTrainerFoundMessage(message)
        || /loading trade menu|initializing trade|searching with link code|bot trainer/i.test(message);
}

function localizeTradeMessage(message, trade) {
    const stateKey = getEffectiveTradeState(trade);
    const key = getConsoleMessageKey(stateKey);
    if (stateKey === 'cancelled') {
        return t('cancelledWithReason', { reason: cleanTerminalReason(message, stateKey) });
    }
    if (!isSpanish() && message && !looksLikeInternalKey(message)) {
        return cleanStatusMessage(message);
    }
    return t(key, { code: tradeCodeText(trade) });
}

function cleanTerminalReason(message, stateKey) {
    const fallback = stateKey === 'cancelled' ? t('terminalFallbackCancel') : t(getConsoleMessageKey(stateKey));
    const text = String(message || fallback || '').trim();
    if (!text) return fallback;

    const cleaned = text
        .replace(/^[-\s]*(trade\s*)?(cancelled|canceled|complete|completed|finished)[:.\s-]*/i, '')
        .trim();

    return humanizeRawReason(cleanStatusMessage(cleaned || fallback));
}

function getConsoleMessageKey(stateKey) {
    return {
        queued: 'queuedConsole',
        initializing: 'initializingConsole',
        searching: 'searchConsole',
        partner: 'partnerConsole',
        processing: 'processingConsole',
        finished: 'finishedConsole',
        cancelled: 'cancelledConsole',
    }[stateKey] || 'waitingLatest';
}

function looksLikeInternalKey(message) {
    return /^[a-z]+Console$/i.test(String(message || '').trim());
}

function cleanStatusMessage(message) {
    return String(message || '').replace(/[*_`▲▼]/g, '').replace(/\s+/g, ' ').trim();
}

function humanizeRawReason(reason) {
    const text = String(reason || '').trim();
    const known = new Set(['TrainerTooSlow', 'NoTrainerFound', 'TrainerLeft',
        'TrainerOfferCanceledQuick', 'TrainerRequestBad', 'IllegalTrade', 'SuspiciousActivity', 'UserCanceled',
        'RoutineCancel', 'ExceptionConnection', 'ExceptionInternal', 'RecoverStart', 'RecoverPostLinkCode',
        'RecoverOpenBox', 'RecoverReturnOverworld', 'RecoverEnterUnionRoom', 'TradeEvolveNotAllowed']);
    if (known.has(text)) return t('reason' + text);
    return text.replace(/([a-z])([A-Z])/g, '$1 $2');
}

function getTradeProgressPercent(trade, stateKey, inQueue, position, total) {
    if (inQueue) {
        return Math.max(10, Math.min(28, (1 - ((position - 1) / total)) * 28));
    }

    return {
        queued: 18,
        initializing: 36,
        searching: 54,
        partner: 72,
        processing: 88,
        finished: 100,
        cancelled: 100,
    }[stateKey] || 18;
}

function getTradeProgressText(trade, stateKey, inQueue, position, total) {
    if (inQueue) {
        return t('positionLine', { position, total });
    }

    return t(getConsoleMessageKey(stateKey), { code: tradeCodeText(trade) });
}

function cleanTerminalValue(value) {
    const text = String(value || '').replace(/[*_`▲▼]/g, '').trim();
    return text || '-';
}

function extractTrainerFound(message) {
    const text = String(message || '');
    const trainerMatch = text.match(/Entrenador(?:\s+[\p{L}\w]+){0,4}\s+encontrado:\s*\**([^*\n.]+)\**/iu)
        || text.match(/Link trade trainer found:\s*([^,\n.]+)/i)
        || text.match(/Trainer found:\s*([^,\n.]+)/i);
    const tidMatch = text.match(/\bTID(?:7)?\**\s*:?\s*_*([0-9]+)_*/i);
    const sidMatch = text.match(/\bSID(?:7)?\**\s*:?\s*_*([0-9]+)_*/i);
    return {
        name: cleanTerminalValue(trainerMatch?.[1]),
        tid: cleanTerminalValue(tidMatch?.[1]),
        sid: cleanTerminalValue(sidMatch?.[1]),
    };
}

function isTrainerFoundMessage(message) {
    return extractTrainerFound(message).name !== '-';
}

function localizeRuntimeInstruction(message) {
    const text = String(message || '').trim();
    if (!text || isTrainerFoundMessage(text)) return '';
    return text.replace(/[*_`▲▼]/g, '').replace(/\s+/g, ' ').trim();
}

function renderSiteGuide() {
    const list = $('site-guide-list');
    if (!list) return;

    const steps = getWebsiteGuideSteps();

    list.innerHTML = steps.map((step, index) => {
        return `<li data-step="${index + 1}">${t(step.key)}</li>`;
    }).join('');
}

function getWebsiteGuideSteps() {
    return [
        { key: 'guideLogin' },
        { key: 'guideCreate' },
        { key: 'guideQueue' },
        { key: 'guideTerminal' },
        ...(state.mode === 'LGPE' ? [{key:'pictocodeGuide'}] : []),
        { key: 'guideProfile' },
    ];
}

function renderTerminal(trade) {
    const list = $('terminal-list');
    const tradeKey = getTradeKey(trade);
    if (tradeKey !== state.terminalTradeKey) {
        state.terminalTradeKey = tradeKey;
        state.terminalSignature = '';
        state.terminalTypingRun++;
        list.innerHTML = '';
        state.terminalTypingQueue = Promise.resolve();
    }

    const lines = getTerminalLines(trade);
    const signature = JSON.stringify(lines);

    if (signature === state.terminalSignature && list.children.length) {
        return;
    }

    state.terminalSignature = signature;
    syncTerminalLines(lines);
}

function maybeCelebrateTrade(trade, stateKey) {
    if (stateKey !== 'finished') return;

    const tradeKey = getTradeKey(trade);
    if (!tradeKey || state.confettiTradeKey === tradeKey) return;

    state.confettiTradeKey = tradeKey;
    launchTerminalConfetti();
    showToast(t('tradeFinishedFileSaved'), { type: 'info', duration: 6500, className: 'toast-anchor-left' });
}

function launchTerminalConfetti() {
    const terminal = $('trade-terminal');
    if (!terminal) return;

    const burst = document.createElement('div');
    burst.className = 'terminal-confetti';
    burst.setAttribute('aria-hidden', 'true');

    const colors = ['#e94e3b', '#ff7d3a', '#f4ecdc', '#f5c557', '#67d39a', '#7aa9ff'];
    const piecesPerSide = 36;
    // Two cannons firing inward and up from the bottom corners.
    const sides = [
        { left: 0, baseAngle: -65, drift: 1 },   // bottom-left -> up and to the right
        { left: 100, baseAngle: -115, drift: -1 }, // bottom-right -> up and to the left
    ];

    sides.forEach((side, sideIndex) => {
        for (let i = 0; i < piecesPerSide; i++) {
            const piece = document.createElement('span');
            const spread = -28 + Math.random() * 56;
            const angle = side.baseAngle + spread;
            const distance = 260 + Math.random() * 320;
            const drift = side.drift * (40 + Math.random() * 80);
            const size = 6 + Math.random() * 7;
            const duration = 1200 + Math.random() * 900;
            const delay = Math.random() * 220;

            piece.style.setProperty('--x', `${Math.cos(angle * Math.PI / 180) * distance + drift}px`);
            piece.style.setProperty('--y', `${Math.sin(angle * Math.PI / 180) * distance}px`);
            piece.style.setProperty('--r', `${Math.random() * 720 - 360}deg`);
            piece.style.setProperty('--s', `${size}px`);
            piece.style.setProperty('--d', `${duration}ms`);
            piece.style.setProperty('--delay', `${delay}ms`);
            piece.style.background = colors[(i + sideIndex) % colors.length];
            piece.style.left = `${side.left}%`;
            piece.style.top = '100%';
            burst.append(piece);
        }
    });

    terminal.append(burst);
    playCelebrationChime();
    setTimeout(() => burst.remove(), 2400);
}

function playCelebrationChime() {
    try {
        const Ctx = window.AudioContext || window.webkitAudioContext;
        if (!Ctx) return;
        if (!state.audioCtx) state.audioCtx = new Ctx();
        const ctx = state.audioCtx;
        if (ctx.state === 'suspended') ctx.resume().catch(() => {});

        const now = ctx.currentTime;
        const master = ctx.createGain();
        master.gain.value = 0.0001;
        master.gain.exponentialRampToValueAtTime(0.18, now + 0.02);
        master.gain.exponentialRampToValueAtTime(0.0001, now + 0.9);
        master.connect(ctx.destination);

        // Quick rising arpeggio: C5, E5, G5, C6
        const notes = [523.25, 659.25, 783.99, 1046.5];
        notes.forEach((freq, i) => {
            const start = now + i * 0.08;
            const osc = ctx.createOscillator();
            const gain = ctx.createGain();
            osc.type = 'triangle';
            osc.frequency.setValueAtTime(freq, start);
            gain.gain.setValueAtTime(0.0001, start);
            gain.gain.exponentialRampToValueAtTime(0.6, start + 0.02);
            gain.gain.exponentialRampToValueAtTime(0.0001, start + 0.35);
            osc.connect(gain).connect(master);
            osc.start(start);
            osc.stop(start + 0.4);
        });

        // Soft pop / shimmer on top
        const pop = ctx.createOscillator();
        const popGain = ctx.createGain();
        pop.type = 'sine';
        pop.frequency.setValueAtTime(1760, now);
        pop.frequency.exponentialRampToValueAtTime(2640, now + 0.18);
        popGain.gain.setValueAtTime(0.0001, now);
        popGain.gain.exponentialRampToValueAtTime(0.25, now + 0.02);
        popGain.gain.exponentialRampToValueAtTime(0.0001, now + 0.45);
        pop.connect(popGain).connect(master);
        pop.start(now);
        pop.stop(now + 0.5);
    } catch {
        // Audio is non-critical; ignore failures (autoplay blocked, no device, etc.)
    }
}

function getTerminalLines(trade) {
    const stateKey = getEffectiveTradeState(trade);
    const pokemon = cleanPokemonName(trade?.pokemon) || t('pokemonLabel');
    const code = tradeCodeText(trade) || '-';
    const inQueue = Boolean(trade?.inQueue);
    const position = trade?.position > 0 ? trade.position : 1;
    const total = trade?.total > 0 ? trade.total : position;
    const trainer = String(trade?.partnerTrainerName || trade?.trainerName || extractTrainerFound(trade?.message).name || '-').trim();
    const tid = cleanTerminalValue(trade?.partnerTid || extractTrainerFound(trade?.message).tid || '-');
    const sid = cleanTerminalValue(trade?.partnerSid || extractTrainerFound(trade?.message).sid || '-');
    const lines = [
        { id: 'connect', text: t('terminalConnect'), kind: 'system' },
        { id: 'queue', text: t('terminalQueue', { pokemon, code }), kind: 'ok' },
    ];

    if (trade?.batchTotal > 1 && stateKey !== 'cancelled') {
        lines.push({ id: 'batch-progress', text: t('batchProgress', { current: trade.batchPosition || 1, total: trade.batchTotal }), kind: 'system' });
    }
    if (stateKey === 'queued') {
        lines.push({
            id: 'position',
            text: t('terminalQueuePosition', { position, total }),
            kind: 'active',
            etaSeconds: trade?.etaSeconds ?? null,
        });
    }

    if (['initializing', 'searching', 'partner', 'processing', 'finished'].includes(stateKey)) {
        lines.push({ id: 'prepare', text: t(state.mode === 'SV' ? 'terminalPrepare' : 'terminalPrepareOther'), kind: stateKey === 'initializing' ? 'active' : 'system' });
    }

    if (['searching', 'partner', 'processing', 'finished'].includes(stateKey)) {
        lines.push({ id: 'search', text: t(trade.pictocodes?.length ? 'pictocodeSearch' : 'terminalSearch', { code }), kind: stateKey === 'searching' ? 'active' : 'ok' });
    }

    if (['partner', 'processing', 'finished'].includes(stateKey)) {
        lines.push({ id: 'found', text: t('terminalFound', { trainer, tid, sid }), kind: stateKey === 'partner' ? 'active' : 'ok' });
        lines.push({ id: 'found-card', kind: 'trainer-card', trainer, tid, sid });
    }

    if (stateKey === 'processing') {
        const instruction = { clone: 'cloneOffer', fixOt: 'fixOtOffer', mystery: 'mysteryOffer', mysteryEgg: 'mysteryOffer' }[trade.tradeKind];
        lines.push({ id: 'offer', text: localizeRuntimeInstruction(trade?.message) || t(instruction || 'terminalOffer'), kind: 'active' });
    }

    if (stateKey === 'finished') {
        lines.push({ id: 'finished', text: t('terminalComplete', { pokemon }), kind: 'ok' });
    } else if (stateKey === 'cancelled') {
        lines.push({ id: 'cancelled', text: t('terminalCancel', { reason: cleanTerminalReason(trade?.message, stateKey) }), kind: 'error' });
    } else if (!['queued', 'initializing', 'searching', 'partner', 'processing'].includes(stateKey)) {
        lines.push({ id: 'wait', text: t('terminalWait'), kind: 'muted' });
    }

    return lines;
}

function syncTerminalLines(lines) {
    const list = $('terminal-list');
    const current = new Map([...list.children].map((item) => [item.dataset.lineId, item]));
    const activeIds = new Set(lines.map((line) => line.id));

    for (const item of [...list.children]) {
        if (!activeIds.has(item.dataset.lineId)) {
            item.remove();
        }
    }

    // The trainer-card line always arrives right after the "found" line in
    // the same render pass -- capture its typing promise so the card can
    // wait for it instead of popping in before the message is readable.
    let foundTypingPromise = null;

    for (const line of lines) {
        const existing = current.get(line.id);

        if (line.kind === 'trainer-card') {
            const reveal = () => {
                if (existing) {
                    updateTrainerCard(existing, line);
                    list.append(existing);
                } else {
                    list.append(buildTrainerCard(line));
                }
            };
            const foundText = current.get('found')?.querySelector('.terminal-text');
            if (foundTypingPromise) {
                foundTypingPromise.then(reveal);
            } else if (!foundText?.classList.contains('typing')) {
                reveal();
            }
            continue;
        }

        if (existing) {
            existing.className = `terminal-line ${line.kind || 'system'}${line.important ? ' important' : ''}`;
            const text = existing.querySelector('.terminal-text');
            const stillTyping = text?.classList.contains('typing');
            if (text && text.textContent !== line.text && !stillTyping) {
                text.textContent = line.text;
            }
            // While the line is still being typed out, the in-flight
            // queueTerminalTyping().then() from its creation will reveal
            // the badge once it's done -- don't jump the gun here.
            if (!stillTyping) {
                syncEtaBadge(existing, line.etaSeconds);
            }
            list.append(existing);
            continue;
        }

        const item = document.createElement('li');
        item.className = `terminal-line ${line.kind || 'system'}${line.important ? ' important' : ''}`;
        item.dataset.lineId = line.id;
        const text = document.createElement('span');
        text.className = 'terminal-text';
        item.append(text);
        list.append(item);
        const typingRun = state.terminalTypingRun;
        const typingPromise = queueTerminalTyping(text, line.text);
        if (line.id === 'found') {
            foundTypingPromise = typingPromise;
        }
        // Don't reveal the ETA badge until the line has finished typing out --
        // otherwise it pops in before the message it belongs to is readable.
        typingPromise.then(() => {
            if (typingRun !== state.terminalTypingRun) return;
            syncEtaBadge(item, line.etaSeconds);
        });
    }
}

/** Live "time remaining" badge next to the queue position line. Lives
 * outside the typed `.terminal-text` node so the per-second tick never
 * fights with the typewriter effect or retypes the sentence.
 * `etaSeconds` is undefined for any line that isn't the position line
 * (no badge at all), 0 once the server stops giving a meaningful
 * estimate (the badge stays, just settles on "almost there" instead of
 * disappearing), and a positive count while there's time left to show. */
function syncEtaBadge(item, etaSeconds) {
    let badge = item.querySelector('.terminal-eta');
    if (etaSeconds === undefined) {
        badge?.remove();
        return;
    }

    if (!badge) {
        badge = document.createElement('span');
        badge.className = 'terminal-eta';
        item.append(badge);
    }

    if (etaSeconds === null) {
        badge.textContent = t('etaUnknown');
    } else if (etaSeconds <= 0) {
        badge.textContent = t('etaNext');
    } else {
        badge.textContent = t('etaApprox', { minutes: Math.max(1, Math.ceil(etaSeconds / 60)) });
    }
}

function formatEtaClock(totalSeconds) {
    const minutes = Math.floor(totalSeconds / 60);
    const seconds = totalSeconds % 60;
    return `${minutes}:${String(seconds).padStart(2, '0')}`;
}

function trainerCardField(label, value, tabular) {
    const row = document.createElement('div');
    row.className = 'trainer-card-row';

    const labelEl = document.createElement('span');
    labelEl.className = 'trainer-card-label';
    labelEl.textContent = label;

    const valueEl = document.createElement('strong');
    valueEl.className = tabular ? 'trainer-card-value tabular' : 'trainer-card-value';
    valueEl.textContent = value;

    row.append(labelEl, valueEl);
    return row;
}

function buildTrainerCard(line) {
    const item = document.createElement('li');
    item.className = 'terminal-line trainer-card';
    item.dataset.lineId = line.id;

    const inner = document.createElement('div');
    inner.className = 'trainer-card-inner';
    for (const corner of ['tl', 'tr', 'bl', 'br']) {
        const span = document.createElement('span');
        span.className = `trainer-card-corner ${corner}`;
        inner.append(span);
    }
    const sweep = document.createElement('span');
    sweep.className = 'trainer-card-sweep';
    inner.append(sweep);

    inner.append(
        trainerCardField(t('trainerCardTrainer'), line.trainer, false),
        trainerCardField('TID', line.tid, true),
        trainerCardField('SID', line.sid, true),
    );

    item.append(inner);
    return item;
}

function updateTrainerCard(item, line) {
    const values = item.querySelectorAll('.trainer-card-value');
    if (values[0]) values[0].textContent = line.trainer;
    if (values[1]) values[1].textContent = line.tid;
    if (values[2]) values[2].textContent = line.sid;
}

function queueTerminalTyping(node, text) {
    const run = state.terminalTypingRun;
    state.terminalTypingQueue = state.terminalTypingQueue.then(async () => {
        if (run !== state.terminalTypingRun) return;
        node.classList.add('typing');
        await typeText(node, text, run);
        node.classList.remove('typing');
        const screen = $('terminal-list').closest('.terminal-screen');
        screen.scrollTop = screen.scrollHeight;
        await delay(90);
    });
    return state.terminalTypingQueue;
}

async function typeText(node, text, run) {
    node.textContent = '';
    const speed = text.length > 90 ? 8 : 14;
    for (const char of text) {
        if (run !== state.terminalTypingRun) return;
        node.textContent += char;
        await delay(char === '.' || char === ':' ? speed * 4 : speed);
    }
}

function delay(ms) {
    return new Promise((resolve) => setTimeout(resolve, ms));
}

function startPolling() {
    stopPolling();
    const generation = state.pollGeneration;
    const tick = async () => {
        if (generation !== state.pollGeneration) return;
        await pollQueue();
        if (generation === state.pollGeneration) state.polling = setTimeout(tick, document.hidden ? 12000 : 5000);
    };
    void tick();
}

function stopPolling() {
    state.pollGeneration++;
    if (state.polling) clearTimeout(state.polling);
    state.polling = null;
}

function startActivityPolling() {
    if (state.activityPolling) clearTimeout(state.activityPolling);
    const tick = async () => {
        await pollActivity();
        state.activityPolling = setTimeout(tick, document.hidden ? 15000 : 4000);
    };
    void tick();
}

async function pollActivity() {
    const result = await api('/api/trade/activity');
    if (!result.success || !Array.isArray(result.events)) return;

    const events = result.events.filter((event) => event?.id && event?.username && event?.pokemon);

    // First poll: remember everything already finished without replaying the
    // whole backlog -- only surface the most recent one as a welcome.
    if (!state.activityBootstrapped) {
        events.forEach((event) => state.activitySeen.add(String(event.id)));
        state.activityBootstrapped = true;
        const latest = events.at(-1);
        if (latest) state.activityQueue.push(latest);
        playActivity();
        return;
    }

    // Each new trade is shown exactly once, then never again.
    events.forEach((event) => {
        const id = String(event.id);
        if (state.activitySeen.has(id)) return;
        state.activitySeen.add(id);
        state.activityQueue.push(event);
    });
    playActivity();
}

function escapeHtml(value) {
    return String(value ?? '')
        .replace(/&/g, '&amp;')
        .replace(/</g, '&lt;')
        .replace(/>/g, '&gt;')
        .replace(/"/g, '&quot;')
        .replace(/'/g, '&#39;');
}

// Sweep the queued trade(s) across once -- enter right, exit left -- then
// clear. New trades that arrive mid-sweep are shown in the next pass.
function playActivity() {
    if (state.activityPlaying) return;

    const ticker = $('activity-ticker');
    const track = $('ticker-track');
    if (!ticker || !track) return;

    const batch = state.activityQueue.splice(0);
    if (!batch.length) {
        track.innerHTML = '';
        ticker.hidden = true;
        return;
    }

    state.activityPlaying = true;
    const verb = escapeHtml(t('activityFinished'));
    const chip = (event) => {
        const user = escapeHtml(event.username);
        const mon = escapeHtml(cleanPokemonName(event.pokemon) || event.pokemon);
        return `<span class="ticker-chip"><strong>${user}</strong> ${verb} <span class="ticker-mon">${mon}</span></span>`;
    };

    track.innerHTML = batch.map(chip).join('');
    ticker.hidden = false;

    const finish = () => {
        track.innerHTML = '';
        ticker.hidden = true;
        state.activityPlaying = false;
        if (state.activityQueue.length) playActivity();
    };

    // Reduced motion: show statically for a moment instead of sweeping.
    if (window.matchMedia?.('(prefers-reduced-motion: reduce)').matches) {
        window.setTimeout(finish, 6000);
        return;
    }

    requestAnimationFrame(() => {
        const viewport = ticker.querySelector('.ticker-viewport');
        const viewWidth = viewport ? viewport.clientWidth : ticker.clientWidth;
        const trackWidth = track.scrollWidth;
        const duration = Math.max(10, (viewWidth + trackWidth) / 90);

        track.style.setProperty('--ticker-from', `${viewWidth}px`);
        track.style.setProperty('--ticker-to', `${-trackWidth}px`);
        track.style.animation = 'none';
        void track.offsetWidth;
        track.style.animation = `tickerScroll ${duration}s linear 1`;
        track.addEventListener('animationend', finish, { once: true });
    });
}

function setHistoryView(open, push = true) {
    closeChoice();
    state.historyView = open;
    $('station-link').setAttribute('aria-current', open ? 'false' : 'page');
    $('history-link').setAttribute('aria-current', open ? 'page' : 'false');
    $('trade-hero').hidden = open;
    $('trade-workspace').hidden = open;
    $('history-page').hidden = !open;
    if (push) window.history.pushState({}, '', open ? '/trade/history' : '/trade');
    if (open) {
        $('history-empty').textContent = state.authenticated ? t('checking') : t('historyLogin');
        if (state.authenticated) void loadHistory();
    }
}

async function loadHistory() {
    if (!state.authenticated) return;
    const epoch = state.authEpoch;
    const result = await api('/api/trade/history');
    if (epoch !== state.authEpoch || !state.authenticated) return;
    if (result.httpStatus === 401) return expireSession();
    if (!result.success) {
        $('history-empty').textContent = result.error || t('historyLoadError');
        return;
    }
    state.history = Array.isArray(result.entries) ? result.entries : [];
    renderHistory();
}

function historyLine(label, value) {
    const row = document.createElement('div');
    const caption = document.createElement('dt'); caption.textContent = label;
    const text = document.createElement('dd'); text.textContent = value || '-';
    row.append(caption, text);
    return row;
}

function renderHistory() {
    const list = $('history-list');
    const term = $('history-search').value.trim().toLocaleLowerCase(isSpanish() ? 'es' : 'en');
    const entries = state.history.filter(entry => [entry.sentPokemon, entry.receivedPokemon, entry.gameMode, entry.tradeType, entry.fileName]
        .some(value => String(value || '').toLocaleLowerCase(isSpanish() ? 'es' : 'en').includes(term)));
    list.replaceChildren();
    $('history-empty').textContent = entries.length ? '' : t(term ? 'historyNoMatches' : 'historyEmpty');
    for (const entry of entries) {
        const item = document.createElement('li'); item.className = 'history-card';
        const heading = document.createElement('h3'); heading.className = 'display-3';
        heading.textContent = entry.sentPokemon || entry.receivedPokemon || t('historyLegacyFile');
        const details = document.createElement('dl'); details.className = 'history-details';
        const when = new Date(entry.completedAt);
        const date = Number.isNaN(when.getTime()) ? '-' : when.toLocaleString(isSpanish() ? 'es' : 'en', { dateStyle: 'medium', timeStyle: 'short' });
        details.append(historyLine(t('mode'), entry.gameMode ? modeLabel(entry.gameMode) : '-'),
            historyLine(t('tradeType'), entry.tradeType ? t(tradeTypeLabel(entry.tradeType)) : '-'),
            historyLine(t('historySent'), entry.sentPokemon), historyLine(t('historyReceived'), entry.receivedPokemon), historyLine(t('historyDate'), date));
        item.append(heading, details);
        if (entry.fileId) {
            const link = document.createElement('a'); link.className = 'ghost-link history-download';
            link.href = '/api/trade/files/' + encodeURIComponent(entry.fileId); link.download = entry.fileName || 'pokemon.pkm';
            link.textContent = t('historyDownload'); item.append(link);
        } else {
            const absent = document.createElement('p'); absent.className = 'help-text'; absent.textContent = t('historyFileExpired'); item.append(absent);
        }
        list.append(item);
    }
}

function toggleGuide(forceOpen = null) {
    const popover = $('guide-popover');
    const button = $('guide-button');
    const open = forceOpen ?? popover.hidden;
    popover.hidden = !open;
    button.setAttribute('aria-expanded', String(open));
    if (open) toggleDownloads(false);
}

function toggleDownloads(forceOpen = null) {
    const popover = $('download-popover');
    const button = $('download-button');
    const open = forceOpen ?? popover.hidden;
    popover.hidden = !open;
    button.setAttribute('aria-expanded', String(open));
    if (open) {
        toggleGuide(false);
        refreshRecentFiles();
    }
}

function toggleTrainerPopover(forceOpen = null) {
    const popover = $('trainer-popover');
    const button = $('profile-trainer');
    const row = button.closest('.trainer-row');
    const open = forceOpen ?? popover.hidden;
    popover.hidden = !open;
    button.setAttribute('aria-expanded', String(open));
    row?.classList.toggle('popover-open', open);
    if (open && row) placePopover(popover, row);
    else row?.classList.remove('flip-up');
}

function toggleCodePopover(forceOpen = null) {
    const popover = $('code-editor');
    const button = $('profile-code');
    const row = button.closest('.trade-code-row');
    const open = forceOpen ?? popover.hidden;
    popover.hidden = !open;
    button.setAttribute('aria-expanded', String(open));
    row?.classList.toggle('popover-open', open);
    if (open && row) {
        placePopover(popover, row);
        window.setTimeout(() => $('trade-code-input').focus(), 0);
    } else {
        row?.classList.remove('flip-up');
    }
}

function placePopover(popover, row) {
    row.classList.remove('flip-up');
    const popRect = popover.getBoundingClientRect();
    const rowRect = row.getBoundingClientRect();
    const margin = 16;
    const overflowBottom = popRect.bottom + margin > window.innerHeight;
    const fitsAbove = rowRect.top - margin > popRect.height;
    if (overflowBottom && fitsAbove) {
        row.classList.add('flip-up');
    }
}

window.addEventListener('message', async (event) => {
    if (event.origin !== window.location.origin || event.source !== state.loginPopup || event.data?.type !== 'tradedex-auth') {
        return;
    }

    state.loginPopup = null;
    if (event.data.success) {
        showToast(t('discordLoginComplete'));
        await initAuth();
    } else {
        showToast(t('discordLoginFailed'));
    }
});

document.addEventListener('DOMContentLoaded', async () => {
    // Localization, mode, and auth are independent -- run them concurrently
    // instead of chaining awaits, so a logged-in user's session resolves
    // (and the login panel never flashes) as soon as possible.
    await initLocalization();
    setupChoiceMenus();
    document.querySelectorAll('#builder-panel input[type=number]').forEach(setupNumberControl);
    STAT_KEYS.forEach(setupIvSlider);
    const modePromise = initMode();
    const authPromise = modePromise.then(initAuth);
    startActivityPolling();

    $('login-button').addEventListener('click', login);
    $('logout-button').addEventListener('click', logout);
    $('trade-form').addEventListener('submit', submitTrade);
    $('preview-button').addEventListener('click', previewTrade);
    $('trade-type').addEventListener('change', changeTradeType);
    $('menu-back').addEventListener('click', () => setMenuScreen(true,true));
    $('trade-kind-grid').addEventListener('keydown',navigateTradeMenu);
    document.addEventListener('keydown', event => {
        if (event.key !== 'Escape' || event.defaultPrevented || !REGION_DETAILS[state.mode]?.launcher ||
            $('trade-panel').hidden || state.historyView || $('trade-panel').dataset.screen !== 'edit' ||
            !event.target.closest('#trade-panel') || event.target.matches('input,textarea,select')) return;
        setMenuScreen(true,true);
    });
    $('builder-tab').addEventListener('click', () => switchEditorView(() => setBuilderActive(true)));
    $('advanced-tab').addEventListener('click', () => switchEditorView(() => setBuilderActive(false)));
    $('builder-export').addEventListener('click', exportBuilderSet);
    const builderChanged = ({target}) => {
        if (target.type === 'range') return; // setupIvSlider dispatches through the number field
        invalidatePreview();
        if (target.id.startsWith('builder-iv-')) {
            syncIvSlider(target.id.slice('builder-iv-'.length));
            return;
        }
        updateBuilderVisuals();
    };
    $('builder-panel').addEventListener('input', builderChanged);
    $('builder-panel').addEventListener('change', builderChanged);
    $('builder-max-ivs').addEventListener('click', () => setBuilderStats(true));
    $('builder-max-training').addEventListener('click', maximizeTraining);
    for (const page of WORKBENCH_PAGES) $('workbench-tab-'+page).addEventListener('click', () => selectWorkbenchPage(page));
    $('regional-feature-shortcut').addEventListener('click', () => {
        selectWorkbenchPage('game');
        $('workbench-tab-game').focus();
    });
    $('builder-clear-stats').addEventListener('click', () => setBuilderStats());
    $('builder-image').addEventListener('error', () => { $('builder-image').hidden = true; });
    $('showdown-set').addEventListener('input', invalidatePreview);
    $('ignore-autoot').addEventListener('change', invalidatePreview);
    $('terminal-copy-code').addEventListener('click', () => copyTradeCode('terminal-code'));
    $('station-link').addEventListener('click', event => {
        if (event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return;
        event.preventDefault();
        if (state.historyView) setHistoryView(false);
        else if (!$('trade-panel').hidden && REGION_DETAILS[state.mode]?.launcher) setMenuScreen(true,true);
    });
    $('history-link').addEventListener('click', event => { event.preventDefault(); setHistoryView(true); });
    $('back-to-trade').addEventListener('click', event => { event.preventDefault(); setHistoryView(false); });
    $('history-search').addEventListener('input', renderHistory);
    window.addEventListener('popstate', () => setHistoryView(window.location.pathname === '/trade/history', false));
    setHistoryView(window.location.pathname === '/trade/history', false);
    $('cancel-button').addEventListener('click', cancelTrade);
    $('pkm-file').addEventListener('change', handlePkmFileChange);
    $('trade-code-input').addEventListener('input', (event) => {
        event.target.value = formatCodeInput(event.target.value);
    });
    $('save-code-button').addEventListener('click', saveTradeCode);
    $('delete-code-button').addEventListener('click', deleteTradeCode);
    $('profile-code').addEventListener('click', (event) => {
        event.stopPropagation();
        if (!$('profile-code').disabled) {
            toggleTrainerPopover(false);
            toggleCodePopover();
        }
    });
    $('profile-trainer').addEventListener('click', (event) => {
        event.stopPropagation();
        if (!$('profile-trainer').disabled) {
            toggleCodePopover(false);
            toggleTrainerPopover();
        }
    });
    $('new-trade-button').addEventListener('click', () => {
        state.composerOpen = true;
        clearPkmFile();
        pollQueue().then(() => $(state.builderActive ? 'builder-pokemon' : 'showdown-set').focus());
    });
    $('guide-button').addEventListener('click', () => toggleGuide());
    $('download-button').addEventListener('click', () => toggleDownloads());
    document.addEventListener('keydown', (event) => {
        if (event.key === 'Escape') {
            toggleGuide(false);
            toggleDownloads(false);
            toggleTrainerPopover(false);
            toggleCodePopover(false);
        }
    });
    document.addEventListener('click', (event) => {
        const widget = $('guide-widget');
        if (!widget.contains(event.target)) {
            toggleGuide(false);
        }
        const downloadWidget = $('download-widget');
        if (!downloadWidget.contains(event.target)) {
            toggleDownloads(false);
        }
        const trainerPopover = $('trainer-popover');
        const trainerButton = $('profile-trainer');
        if (!trainerPopover.contains(event.target) && event.target !== trainerButton) {
            toggleTrainerPopover(false);
        }
        const codePopover = $('code-editor');
        const codeButton = $('profile-code');
        if (!codePopover.contains(event.target) && event.target !== codeButton) {
            toggleCodePopover(false);
        }
    });
    $('clear-file-button').addEventListener('click', (event) => {
        event.preventDefault();
        event.stopPropagation();
        clearPkmFile();
    });
    await Promise.all([modePromise, authPromise]);
});
