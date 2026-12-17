'use strict';
const $ = (id) => document.getElementById(id);

const report = [
  { count: 10000, cpu: 65.855, gpu: 42.807, integration: 0.966, step: 1.819, dispatch: 0.063, cpuVisible: 9991, gpuVisible: 9989 },
  { count: 100000, cpu: 35.429, gpu: 44.746, integration: 0.534, step: 1.726, dispatch: 0.039, cpuVisible: 99896, gpuVisible: 99895 },
  { count: 250000, cpu: 40.096, gpu: 36.754, integration: 0.908, step: 5.079, dispatch: 0.047, cpuVisible: 249717, gpuVisible: 249719 },
];
const buttons = [...$('presets').children];
function choose(count) {
  const record = report.find((r) => r.count === count);
  buttons.forEach((b) => b.setAttribute('aria-pressed', String(+b.dataset.count === count)));
  const budget = 1000 / Number($('budget').value);
  const gap = ms => Math.abs(ms - budget).toFixed(2) + ' ms ' + (ms > budget ? 'over' : 'under');
  $('margin').textContent = budget.toFixed(2) + ' ms budget · CPU ' + gap(record.cpu) +
    ' · Compute ' + gap(record.gpu) + '. Based on editor means.';
  $('metrics').replaceChildren();
  for (const [label, key] of [
    ['CPU Burst', 'cpu'],
    ['GPU Compute', 'gpu'],
  ]) {
    const wrapper = document.createElement('div'),
      heading = document.createElement('div');
    heading.className = 'row even';
    heading.textContent = label;
    const n = document.createElement('b');
    n.textContent = record[key].toFixed(3) + ' ms';
    heading.append(n);
    const bar = document.createElement('meter');
    bar.max = 70;
    bar.value = record[key];
    bar.setAttribute('aria-label', label + ' frame duration in milliseconds');
    wrapper.append(heading, bar);
    $('metrics').append(wrapper);
  }
  for (const key of ['integration', 'step', 'dispatch'])
    $(key).textContent = record[key].toFixed(3) + ' ms';
  $('visible').textContent = 'Visible particles · CPU ' + record.cpuVisible.toLocaleString('en-US') +
    ' · GPU ' + record.gpuVisible.toLocaleString('en-US');
}
$('download').onclick = () => {
  const rows = [['capture_utc', 'gpu', 'cpu', 'api', 'concurrent_editor', 'warmup_frames',
    'measured_frames', 'particles', 'backend', 'mean_frame_ms', 'cpu_integration_ms',
    'cpu_step_ms', 'dispatch_submission_ms', 'visible_particles', 'managed_bytes_per_update']];
  for (const r of report) {
    const meta = ['2026-11-01T13:08Z', 'GTX 1660 SUPER', 'i3-13100F', 'Direct3D12', true, 30, 120, r.count];
    rows.push([...meta, 'CPUBurstJobs', r.cpu, r.integration, r.step, '', r.cpuVisible, 0]);
    rows.push([...meta, 'GPUCompute', r.gpu, '', '', r.dispatch, r.gpuVisible, 0]);
  }
  const csv = rows.map(row => row.join(',')).join('\r\n') + '\r\n';
  const link = document.createElement('a');
  link.href = URL.createObjectURL(new Blob([csv], { type: 'text/csv;charset=utf-8' }));
  link.download = 'blackhole-unity-editor-2026-11-01.csv';
  document.body.append(link);
  link.click();
  link.remove();
  setTimeout(() => URL.revokeObjectURL(link.href), 1000);
};
buttons.forEach((b) => (b.onclick = () => choose(+b.dataset.count)));
$('budget').onchange = () => choose(Number($('presets').querySelector('[aria-pressed="true"]').dataset.count));
choose(100000);
