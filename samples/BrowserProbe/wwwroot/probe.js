// The page's side of the probe: a canvas that shows the text, the text being composed (underlined) and the caret.
const canvas = document.getElementById('editor');
const context = canvas.getContext('2d');
const font = '18px system-ui, sans-serif';

// Returns the caret's x, in CSS pixels from the canvas's left edge.
export function draw(text, caret, composed) {
  context.clearRect(0, 0, canvas.width, canvas.height);
  context.font = font;
  context.fillStyle = '#111';
  context.textBaseline = 'middle';
  context.fillText(text, 8, 20);
  const x = 8 + context.measureText(text.slice(0, caret)).width;
  if (composed > 0) {
    const from = 8 + context.measureText(text.slice(0, caret - composed)).width;
    context.fillRect(from, 32, x - from, 1);
  }
  context.fillRect(x, 8, 1, 24);
  return x;
}

export function query() { return globalThis.location.search; }

export function ready() {
  document.getElementById('status').textContent = 'Click the box and type, with an input method if you have one.';
  const program = globalThis.probeExports.Program;
  // The canvas keeps the click; the textarea the library added takes the keyboard.
  canvas.addEventListener('pointerdown', e => {
    e.preventDefault();
    canvas.classList.add('focused');
    program.Focus(true);
  });
  document.addEventListener('pointerdown', e => {
    if (e.target !== canvas && canvas.classList.contains('focused')) {
      canvas.classList.remove('focused');
      program.Focus(false);
    }
  });
}
