(() => {
  // Paired samples from cloud.csv, ordered by simulation time.
  const runs = [[[4096, 0.431458], [4096, 0.48019], [4096, 0.53857], [4096, 0.606183], [4096, 0.683643], [4096, 0.772919], [4096, 0.878128], [4096, 1.007784], [4096, 1.183777], [3874, 1.288327], [3309, 1.272176], [2601, 1.206973], [1946, 1.130555], [1344, 1.036091]], [[4096, 0.425509], [4096, 0.455649], [4096, 0.485752], [4096, 0.5218], [4096, 0.572368], [4096, 0.640716], [4096, 0.722619], [4096, 0.817191], [4096, 0.937172], [4048, 1.090916], [3542, 1.077378], [2767, 1.006873], [1902, 0.890927], [1127, 0.762102]]];
  const panel = document.querySelector('#cloud');
  const slider = panel.querySelector('input');
  const cursor = panel.querySelector('line');
  panel.querySelectorAll('polyline').forEach((curve, i) => {
    curve.setAttribute('points', runs[i].map(([count], j) =>
      [50 * j, 135 - 130 * count / 4096].join(',')).join(' '));
  });

  function show() {
    const j = slider.valueAsNumber - 1;
    cursor.setAttribute('x1', 50 * j);
    cursor.setAttribute('x2', 50 * j);
    const label = slider.value + ' s / step ' + slider.value * 60;
    slider.setAttribute('aria-valuetext', label);
    panel.querySelector('output').textContent = label;
    panel.querySelectorAll('.pair div').forEach((card, i) => {
      const [count, radius] = runs[i][j];
      card.querySelector('strong').textContent = count.toLocaleString('en-US');
      card.querySelector('span').textContent = 'RMS radius ' + radius.toFixed(3);
    });
    const delta = runs[1][j][0] - runs[0][j][0];
    panel.querySelector('[aria-live]').textContent = delta
      ? 'The fluid run retains ' + Math.abs(delta) + (delta > 0 ? ' more' : ' fewer') + ' particles at this step.'
      : 'Both runs retain the same number of particles. Compare their spread above.';
  }
  slider.addEventListener('input', show);
  show();
})();
