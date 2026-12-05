const fs = require('fs');
const vm = require('vm');
const assert = require('assert');
const path = require('path');
let milliseconds = 0;
let mutations = 0;
function clip(name, parent) {
    let depth = 0;
    const result = { name, _parent: parent, _y: 0,
        getNextHighestDepth: () => ++depth,
        removeMovieClip() {}, beginFill(color) { this.fill = color; }, endFill() {},
        moveTo(x, y) { this.path = [[x, y]]; }, lineTo(x, y) { this.path.push([x, y]); }, swapDepths() {},
        createEmptyMovieClip(child) { return this[child] = clip(child, this); },
        createTextField(child) { this[child] = { text: '', _parent: this,
            setTextFormat() { this.formattedText = this.text; } }; },
        attachMovie(symbol, child, level, options) {
            const control = this[child] = clip(child, this);
            Object.assign(control, options);
            control.btnTxt = { _parent: control, text: '', setTextFormat() {} };
            return control;
        }
    };
    return result;
}
const content = clip('content');
content.lumenNow = clip('empty', content);
content.lumenLoading = clip('loading', content);
content.lumenHeader = clip('emptyHeader', content);
content.BOUNDING_BOX = {};
const site = {
    CONTENT: content, isMP: false, lumenRenderedPage: 'AGORA', dataProviderUI: {92: [3, 0]},
    browser: {
        RESIZE_WEBSITE() { content._y = 0; },
        SET_PAGE_BUTTONS() { content._y = 0; },
        SET_TITLEBAR_TEXT() {}, GO_TO_WEBPAGE() { mutations++; }, setFlags() { mutations++; }
    },
    lumenDrawLogo() {}, lumenDrawIcon() {}
};
const context = vm.createContext({ TIMELINE: site, getTimer: () => milliseconds, TextFormat: function () {} });
for (const file of ['CommonHeader.as', 'NowSite.as']) {
    vm.runInContext(fs.readFileSync(path.join(__dirname, file), 'utf8'), context);
}
const row = (id, name, role, seq, end, situation = 2, available = 0, present = 1, busy = 1, area = 'clinic') =>
    [id, name, role, role === 'doctor' ? 'Médico' : 'Enfermagem', '31/12 16:00', '01/01 00:00',
        '02h15', 'Presente', 'Realizando consulta', 'Diagnóstico II', 0, available, present, busy,
        'Em plantão', seq, 135, situation, end, area];
const doctor = row('doc-a', 'Zara', 'doctor', 1, '1065585600');
const nurse = row('nurse-b', 'Ana', 'nurse', 1, '1065585700', 1, 0, 0, 0, 'ward');
function publish(seq, rows = [doctor, nurse], available = 1) {
    site.dataProviderUI[89] = [2603, seq, rows.length, 1, 1, 0, 1, 1, '03/12/2026 10:00', 3, available];
    rows.forEach((item, index) => {
        site.dataProviderUI[8000 + index] = item.slice();
        site.dataProviderUI[8000 + index][15] = seq;
    });
}
publish(1);
site.lumenRenderNow(true);
assert.match(content.lumenNow.updated.text, /indisponíveis/, 'Cached data cannot prove freshness on page entry');
publish(2);
milliseconds = 1000;
site.lumenRenderNow(false);
assert.match(content.lumenNow.updated.text, /Atualizado/);
const background = content.lumenNow.shape1;
assert.strictEqual(background.fill, 0xEDF0ED, 'Hospital Agora lacks an opaque page background');
assert(background.path[0][0] < -110 && background.path[0][1] <= -74 &&
    background.path[1][0] > 1270, 'Page background does not cover the native Eyefind width and top');
assert(background._height >= content.BOUNDING_BOX._height,
    'Page background stops before the bottom of the scrollable content');
publish(22);
site.dataProviderUI[89][8] = '03/12/2026 10:01';
milliseconds = 1500;
site.lumenRenderNow(false);
assert.strictEqual(content.lumenNow.updated.formattedText, content.lumenNow.updated.text,
    'Timestamp refresh lost its text format');
assert.strictEqual(content.lumenNow.staff0.btnTxt.text, 'Ana', 'Default ordering should be by name');
assert.match(content.lumenNow.areaTitle0.text, /Clínica/);
assert.match(content.lumenNow.areaTitle1.text, /Enfermaria/);
assert.match(content.lumenNow.areaTitle2.text, /Emergência/);
assert.match(content.lumenNow.areaCount2.text, /Planejada/);
assert.match(content.lumenNow.state0.text, /Enfermaria/);
assert.strictEqual(content.lumenHeader.nav3.btnTxt.text.trim(), 'Agora', 'Fourth native navigation link missing');
assert.strictEqual(site.dataProviderUI[92][1], 0, 'Test must exercise observation outside player duty');
const stateBefore = JSON.stringify(site.dataProviderUI);
content.lumenNow.area.buttonEvent();
assert.strictEqual(site.lumenNowArea, 'clinic');
assert.strictEqual(content.lumenNow.staff0.btnTxt.text, 'Zara', 'Clinic filter included ward staff');
content.lumenNow.area.buttonEvent();
assert.strictEqual(site.lumenNowArea, 'ward');
assert.strictEqual(content.lumenNow.staff0.btnTxt.text, 'Ana', 'Ward filter excluded ward staff');
content.lumenNow.area.buttonEvent();
assert.strictEqual(site.lumenNowArea, 'emergency');
assert.match(content.lumenNow.empty.text, /Nenhum funcionário/, 'Planned emergency showed assigned staff');
site.lumenNowArea = 'all'; site.lumenRenderNow(false);
content.lumenNow.role.buttonEvent();
assert.strictEqual(site.lumenNowRole, 'doctor');
assert.strictEqual(content.lumenNow.staff0.btnTxt.text, 'Zara');
content.lumenNow.staff0.buttonEvent();
assert.strictEqual(site.lumenNowSelected, 'doc-a');
assert.match(content.lumenNow.detailName.text, /Zara/);
assert.strictEqual(JSON.stringify(site.dataProviderUI), stateBefore, 'Presentation controls changed native data');
content._y = -120;
publish(3, [nurse, doctor]);
site.dataProviderUI[8001][8] = 'Indo ao computador';
site.dataProviderUI[8001][10] = 1;
milliseconds = 2000;
site.lumenRenderNow(false);
assert.strictEqual(site.lumenNowSelected, 'doc-a', 'Refresh/reordering lost selected identity');
assert.strictEqual(site.lumenNowRole, 'doctor', 'Refresh reset role filter');
assert.strictEqual(content._y, -120, 'Refresh reset native scroll position');
assert.strictEqual(content.lumenNow.detailActivity.text, 'Indo ao computador');
assert.match(content.lumenNow.detailPlace.text, /^Destino:/, 'Destination shown as current location');
assert.strictEqual(mutations, 0, 'Read-only controls invoked browser/game actions');
// A mixed capture must not replace the complete snapshot or renew its heartbeat.
site.dataProviderUI[8001][15] = 99;
assert.strictEqual(site.lumenReadNow(), undefined);
milliseconds = 7001;
content.lumenNow.onEnterFrame();
assert.match(content.lumenNow.updated.text, /indisponíveis/, 'Stale data must expire without UPDATE_TEXT');
assert.strictEqual(site.lumenNowSelected, 'doc-a', 'Outage discarded selected identity');
publish(4);
milliseconds = 8000;
site.lumenRenderNow(false);
assert.match(content.lumenNow.updated.text, /Atualizado/, 'Fresh data did not recover from outage');
assert.strictEqual(site.lumenNowSelected, 'doc-a');
site.lumenNowRole = 'all'; site.lumenNowSort = 'end';
const sorted = site.lumenNowRows([nurse, doctor]);
assert.strictEqual(sorted[0][0], 'doc-a', 'End ordering should be chronological, independent of name');
site.lumenNowSituation = 'entering';
assert.strictEqual(site.lumenNowRows([doctor, nurse]).length, 1);
site.lumenNowSituation = 'available';
assert.strictEqual(site.lumenNowRows([doctor, nurse]).length, 0);
site.dataProviderUI[8001][0] = site.dataProviderUI[8000][0];
assert.strictEqual(site.lumenReadNow(), undefined, 'Duplicate IDs accepted');
publish(5, [doctor], 0);
milliseconds = 9000;
site.lumenRenderNow(false);
assert.match(content.lumenNow.updated.text, /indisponíveis/, 'Explicit capture failure shown as fresh');
publish(6);
site.dataProviderUI[92] = [4, 0];
assert.strictEqual(site.lumenReadNow(), undefined, 'Capture from prior duty generation accepted');
site.dataProviderUI[92] = [3, 0];
publish(7);
site.dataProviderUI[89][7] = 0;
site.lumenNowSituation = 'all'; milliseconds = 10000;
site.lumenRenderNow(false);
assert.match(content.lumenNow.note.text, /Equipe de sessão/, 'Missing roster must be explicit');
// A duty change with identical rows must rebuild locally guarded controls.
site.dataProviderUI[92] = [4, 0];
publish(8);
site.dataProviderUI[89][9] = 4;
site.dataProviderUI[89][7] = 0;
milliseconds = 11000;
site.lumenRenderNow(false);
assert.strictEqual(content.lumenNow.role.lumenContextKey, '4|0', 'Duty generation left stale local control guards');
// Native dataset remains unchanged by all filter/sort/detail interactions.
assert.strictEqual(mutations, 0);
assert.strictEqual(typeof stateBefore, 'string');
console.log('Hospital Agora passed: native rendering, off-duty reading, atomic snapshots, filters, chronological ordering, stable identity/scroll, heartbeat expiry/recovery and no game commands.');
