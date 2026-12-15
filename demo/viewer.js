'use strict';
const $ = (id) => document.getElementById(id);

const report = [
  { count: 10000, cpu: 65.855, gpu: 42.807, integration: 0.966, step: 1.819, dispatch: 0.063 },
  { count: 100000, cpu: 35.429, gpu: 44.746, integration: 0.534, step: 1.726, dispatch: 0.039 },
  { count: 250000, cpu: 40.096, gpu: 36.754, integration: 0.908, step: 5.079, dispatch: 0.047 },
];
const buttons = [...$('presets').children];
function choose(count) {
  const record = report.find((r) => r.count === count);
  buttons.forEach((b) => b.setAttribute('aria-pressed', String(+b.dataset.count === count)));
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
}
buttons.forEach((b) => (b.onclick = () => choose(+b.dataset.count)));
choose(100000);
