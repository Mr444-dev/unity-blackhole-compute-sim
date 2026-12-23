const $ = (id) => document.getElementById(id);
const canvas = document.querySelector("canvas"),
  ctx = canvas.getContext("2d");
const bg = document.createElement("canvas");
bg.width = bg.height = 900;
const g = bg.getContext("2d");
const dt = 0.02,
  count = 30000;
function orbit(offset, speed, step = dt, probe = false) {
  let x = 8,
    y = 0,
    u = 0,
    v = speed / Math.sqrt(8),
    r = 8,
    min = 8,
    error = 0;
  const energy = () => 0.5 * (u * u + v * v) - 1 / (r - offset);
  const start = energy(),
    points = [[x, y]];
  for (let i = 1; i <= Math.round(600 / step); i++) {
    const a = -step / 2 / (r * (r - offset) ** 2);
    u += x * a;
    v += y * a;
    x += step * u;
    y += step * v;
    r = Math.hypot(x, y);
    min = Math.min(min, r);
    if (probe) {
      if (r <= 1.05) return true;

    }
    if (!probe) points.push([x, y]);
    if (r <= 1.05) break;
    const b = -step / 2 / (r * (r - offset) ** 2);
    u += x * b;
    v += y * b;
    if (!probe) error = Math.max(error, Math.abs((energy() - start) / start));
  }
  if (probe) return false;
  return {
    points,
    min,
    error,
    captured: min <= 1.05,
    color: offset ? "#ffc273" : "#63dcff",
  };
}
function circle(c, x, y, r, color) {
  c.fillStyle = color;
  c.beginPath();
  c.arc(x, y, r, 0, Math.PI * 2);
  c.fill();
}
let runs,
  t = 0,
  playing = !matchMedia("(prefers-reduced-motion: reduce)").matches;
function compute() {
  t = 0;
  const speed = Number($("v").value);
  $("speed").textContent = speed + "%";
  for (const b of document.querySelectorAll("#presets button"))
    b.setAttribute("aria-pressed", Number(b.value) === speed);
  runs = [orbit(0, speed / 100), orbit(1, speed / 100)];
  const scale =
    390 /
    Math.max(
      8,
      ...runs.map((run) =>
        run.points.reduce((m, [x, y]) => Math.max(m, Math.hypot(x, y)), 0),
      ),
    );
  const glow = g.createRadialGradient(450, 450, 0, 450, 450, 450);
  glow.addColorStop(0, "#492523");
  glow.addColorStop(0.33, "#141726");
  glow.addColorStop(1, "#060911");
  g.fillStyle = glow;
  g.fillRect(0, 0, 900, 900);
  for (let i = 0; i < 1300; i++)
    circle(
      g,
      450 + 449 * Math.sin(i * 37),
      450 + 449 * Math.sin(i * 13.21),
      (i % 4) * 0.38,
      "#adcfff60",
    );
  for (const r of [3, 5, 8]) {
    g.setLineDash(r === 3 ? [6, 8] : []);
    circle(g, 450, 450, r * scale, "transparent");
    g.strokeStyle = r === 3 ? "#ffe9c188" : "#aabde42a";
    g.lineWidth = 2;
    g.stroke();
  }
  g.setLineDash([]);
  g.shadowColor = "#ff8942";
  g.shadowBlur = 35;
  circle(g, 450, 450, scale + 2, "#ffb96a");
  g.shadowBlur = 0;
  circle(g, 450, 450, scale, "black");
  runs.forEach((run, i) => {
    $(i ? "pw" : "newton").textContent = run.captured
      ? "Captured at t = " + ((run.points.length - 1) * dt).toFixed(2)
      : run.min.toFixed(3) + " Rₛ";
    run.xy = run.points.map(([x, y]) => [450 + x * scale, 450 - y * scale]);
    g.beginPath();
    for (const [x, y] of run.xy) g.lineTo(x, y);
    g.strokeStyle = run.color + "ae";
    g.lineWidth = 2.6;
    g.stroke();
  });
  $("result").textContent = runs[1].captured
    ? "The amber particle crosses the cutoff. The Newtonian orbit stays bound."
    : "Both survive the time window. Lower the speed to find the capture boundary.";
  $("error").textContent =
    "Peak relative energy drift before cutoff · Newton " +
    runs[0].error.toExponential(2) +
    " · PW " +
    runs[1].error.toExponential(2);
  draw();
}
function draw() {
  ctx.drawImage(bg, 0, 0);
  for (const run of runs) {
    const i = Math.floor(t);
    if (i >= run.xy.length) continue;
    ctx.shadowColor = run.color;
    ctx.shadowBlur = 18;
    circle(ctx, ...run.xy[i], 8, run.color);
    ctx.shadowBlur = 0;
  }
}
let last = 0;
function frame(now) {
  if (playing) {
    t = (t + Math.min(50, now - last) * 2) % count;
    draw();
  }
  last = now;
  requestAnimationFrame(frame);
}
function update() {
  $("play").textContent = playing ? "Pause" : "Play";
}
$("play").onclick = () => {
  playing = !playing;
  update();
};
$("restart").onclick = () => {
  t = 0;
  draw();
};
$("v").oninput = compute;
for (const b of document.querySelectorAll("#presets button"))
  b.onclick = () => {
    $("v").value = b.value;
    compute();
  };
function boundary(step) {
  let low = 0.85,
    high = 1.15;
  if (!orbit(1, low, step, true) || orbit(1, high, step, true)) throw new Error("Capture bracket missing");
  for (let i = 0; i < 13; i++) {
    const mid = (low + high) / 2;
    if (orbit(1, mid, step, true)) low = mid;
    else high = mid;
  }
  return [(100 * low).toFixed(4), (100 * high).toFixed(4)];
}
$("scan").onclick = () => {
  $("bounds").textContent = [dt, dt / 2]
    .map((step) => {
      const [a, b] = boundary(step);
      return "Δt = " + step + " · " + a + "% captured / " + b + "% survived";
    })
    .join(" | ");
};
$("csv").onclick = () => {
  const rows = ["model,time,x,y"];
  for (const [index, run] of runs.entries()) {
    run.points.forEach(([x, y], i) =>
      rows.push([index ? "PW" : "Newton", (dt * i).toFixed(2), x, y].join(",")),
    );
  }
  const a = document.createElement("a");
  a.href = URL.createObjectURL(
    new Blob([rows.join("\n")], { type: "text/csv" }),
  );
  a.download = "orbit-" + $("v").value + ".csv";
  a.click();
  setTimeout(() => URL.revokeObjectURL(a.href), 1000);
};
compute();
update();
requestAnimationFrame(frame);


