const fs = require('fs');
const vm = require('vm');
const assert = require('assert');
const path = require('path');
function definition(file, name) {
    const source = fs.readFileSync(path.join(__dirname, file), 'utf8');
    const start = source.indexOf('TIMELINE.' + name + ' = function');
    const end = source.indexOf('\n   };', start);
    assert(start >= 0 && end > start, 'Production function missing: ' + name);
    return source.slice(start, end + '\n   };'.length);
}
const removed = { removeMovieClip() {} };
const calls = [];
const timeline = {
    dataProviderUI: { 92: ['st-friacre', 'St. Friacre', 2, 1] },
    CONTENT: { lumenHospital: removed, lumenPatients: removed, lumenAgenda: removed },
    lumenRenderPatients: value => calls.push(value),
    lumenRenderAgenda() {}, lumenRenderHome() {}
};
const context = vm.createContext({ TIMELINE: timeline, lumenPopulateOriginal() {} });
vm.runInContext(definition('CommonHeader.as', 'lumenSyncHospitalContext'), context);
assert(timeline.lumenSyncHospitalContext());
timeline.lumenPatientId = 'patient-a';
delete timeline.dataProviderUI[92];
assert.strictEqual(timeline.lumenSyncHospitalContext(), false);
assert.strictEqual(timeline.lumenPatientId, 'patient-a', 'Partial updates must preserve selected patient');
timeline.dataProviderUI[92] = ['st-friacre', 'St. Friacre', 2, 1];
assert(timeline.lumenSyncHospitalContext());
assert.strictEqual(timeline.lumenPatientId, 'patient-a', 'Same context must preserve selected patient');
timeline.dataProviderUI[92] = ['central-los-santos', 'Central', 3, 1];
assert(timeline.lumenSyncHospitalContext());
assert.strictEqual(timeline.lumenPatientId, '', 'Real context changes must clear selected patient');
vm.runInContext(definition('EyefindHome.as', 'POPULATE_TEXT'), context);
timeline.POPULATE_TEXT('PACIENTES', null, true);
timeline.POPULATE_TEXT('PACIENTES', null, true);
timeline.POPULATE_TEXT('PACIENTES', null, false);
assert.deepStrictEqual(calls, [true, false, false], 'Repeated refreshes must not reset the record');
timeline.POPULATE_TEXT('AGENDA', null, true);
timeline.POPULATE_TEXT('PACIENTES', null, true);
assert.strictEqual(calls[calls.length - 1], true, 'Actual page entry must still initialize navigation');
console.log('Patient navigation passed: refreshes, partial context, stable context, real context change and page re-entry.');
vm.runInContext(definition('PatientsSite.as', 'lumenExamVisible'), context);
vm.runInContext(definition('PatientsSite.as', 'lumenExamStatus'), context);
for (let status = 0; status <= 4; status++) {
    const exam = ['patient-a', 'Exam', status];
    assert.strictEqual(timeline.lumenExamVisible('patient-a', exam, 0), status > 0,
        'Record must show every requested exam state, excluding unrequested exams');
    assert.strictEqual(timeline.lumenExamVisible('patient-a', exam, 5), true,
        'Request tab must keep the exam catalog');
    assert.strictEqual(timeline.lumenExamVisible('patient-b', exam, 0), false,
        'Exam data from another patient must be excluded');
}
assert.strictEqual(timeline.lumenExamVisible('patient-a', undefined, 0), false);
assert.strictEqual(timeline.lumenExamStatus(1), 'Solicitado');
assert.strictEqual(timeline.lumenExamStatus(2), 'Em realização');
assert.strictEqual(timeline.lumenExamStatus(3), 'Em processamento');
assert.strictEqual(timeline.lumenExamStatus(4), 'Realizado');
console.log('Exam visibility passed: requested, running, processing, completed, catalog and patient isolation.');
timeline.CONTENT.BOUNDING_BOX = {};
timeline.CONTENT.getNextHighestDepth = () => 10;
timeline.CONTENT.lumenHeader = { lumenPage: 'PACIENTES', lumenButtons: [], swapDepths() {} };
timeline.browser = {
    RESIZE_WEBSITE() { timeline.CONTENT._y = 0; },
    SET_PAGE_BUTTONS() { timeline.CONTENT._y = 0; }
};
context.TextFormat = function () {};
vm.runInContext(definition('CommonHeader.as', 'lumenResizePreservingScroll'), context);
vm.runInContext(definition('CommonHeader.as', 'lumenSetPageButtons'), context);
for (const y of [0, -250, -1373]) {
    timeline.CONTENT._y = y;
    timeline.lumenResizePreservingScroll(2000);
    timeline.lumenSetPageButtons('PACIENTES', []);
    assert.strictEqual(timeline.CONTENT._y, y, 'Native resize/button refresh must preserve scroll, including exact bottom');
    assert.strictEqual(timeline.CONTENT.lumenHeader._y, -y, 'Fixed header must follow preserved scroll');
}
timeline.lumenResizePreservingScroll(1000);
assert.strictEqual(timeline.CONTENT._y, -373, 'Shrinking content must clamp to new bottom rather than jump to top');
assert.strictEqual(timeline.resetScroll, false);
console.log('Scroll preservation passed: top, middle, bottom, button refresh and shrinking content.');
