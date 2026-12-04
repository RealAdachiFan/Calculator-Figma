// ===== Состояние =====
const state = {
  mode: 'standard',      // standard | programmer
  base: 16,              // активная система счисления (программный режим)
  expr: '',              // текущее выражение (строка на дисплее)
  justEvaluated: false
};

const display = document.getElementById('display');
const historyList = document.getElementById('historyList');

// ===== Рендер =====
function render() {
  display.classList.remove('error');
  display.textContent = state.expr || '0';
  document.getElementById('modeLabel').textContent =
    state.mode === 'standard' ? 'Обычный Калькулятор' : 'Программный Калькулятор';
  updateBases();
  updateKeyAvailability();
}

function showCalcError(msg) {
  display.textContent = msg;
  display.classList.add('error');
  state.expr = '';
}

// ===== Системы счисления =====
function currentValue() {
  // значение последнего числа или всего выражения
  try { return evaluate(state.expr || '0'); } catch { return 0; }
}

function updateBases() {
  if (state.mode !== 'programmer') return;
  let v;
  try { v = Math.trunc(evaluate(state.expr || '0')); } catch { v = 0; }
  document.getElementById('valHex').textContent = v.toString(16).toUpperCase();
  document.getElementById('valDec').textContent = v.toString(10);
  document.getElementById('valOct').textContent = v.toString(8);
  document.getElementById('valBin').textContent = v.toString(2);
}

function updateKeyAvailability() {
  if (state.mode !== 'programmer') return;
  const allowed = '0123456789ABCDEF'.slice(0, state.base);
  document.querySelectorAll('#keypadProgrammer [data-insert]').forEach(btn => {
    const ch = btn.dataset.insert;
    if (/^[0-9A-F]$/.test(ch)) btn.disabled = !allowed.includes(ch);
  });
}

// ===== Вычисление =====
function evaluate(expr) {
  let e = expr.replace(/,/g, '.').trim();
  if (!e) return 0;
  // только разрешённые символы
  if (!/^[0-9A-Fa-f+\-*/%().<<>>\s]+$/.test(e)) throw new Error('bad');

  if (state.mode === 'programmer') {
    // числа из активной системы -> десятичные
    e = e.replace(/[0-9A-F]+/g, tok => String(parseInt(tok, state.base)));
    if (/NaN/.test(e)) throw new Error('bad');
    const r = Function('"use strict"; return (' + e + ')')();
    if (!isFinite(r)) throw new Error('div0');
    return Math.trunc(r);
  } else {
    // процент: число% -> (число/100)
    e = e.replace(/(\d+(?:\.\d+)?)%/g, '($1/100)');
    const r = Function('"use strict"; return (' + e + ')')();
    if (!isFinite(r)) throw new Error('div0');
    return r;
  }
}

function formatResult(r) {
  if (state.mode === 'programmer') return r.toString(state.base).toUpperCase();
  return String(Math.round(r * 1e10) / 1e10).replace('.', ',');
}

function doEquals(saveHistory) {
  if (!state.expr) return;
  const original = state.expr;
  try {
    const r = evaluate(state.expr);
    state.expr = formatResult(r);
    state.justEvaluated = true;
    if (saveHistory) {
      const li = document.createElement('li');
      li.textContent = original + ' = ' + state.expr;
      historyList.prepend(li);
    }
    render();
  } catch {
    showCalcError('Ошибка выражения');
  }
}

// ===== Действия кнопок =====
function insert(str) {
  if (state.justEvaluated && /^[0-9A-F]$/.test(str)) state.expr = '';
  state.justEvaluated = false;
  state.expr += str;
  render();
}

function applyUnary(fn) {
  try {
    const r = fn(evaluate(state.expr || '0'));
    if (!isFinite(r)) throw new Error();
    state.expr = formatResult(state.mode === 'programmer' ? Math.trunc(r) : r);
    state.justEvaluated = true;
    render();
  } catch { showCalcError('Ошибка'); }
}

const actions = {
  clear:  () => { state.expr = ''; state.justEvaluated = false; render(); },
  ce:     () => { state.expr = ''; state.justEvaluated = false; render(); },
  back:   () => { state.expr = state.expr.replace(/(<<|>>)$/, '').slice(0, -1); render(); },
  eval:   () => doEquals(false),
  equals: () => doEquals(true),
  negate: () => {
    if (!state.expr) return;
    state.expr = state.expr.startsWith('-(') && state.expr.endsWith(')')
      ? state.expr.slice(2, -1) : '-(' + state.expr + ')';
    render();
  },
  percent: () => insert('%'),
  inv:  () => applyUnary(v => 1 / v),
  sqr:  () => applyUnary(v => v * v),
  sqrt: () => applyUnary(v => Math.sqrt(v)),
  noop: () => {}
};

document.querySelectorAll('.key').forEach(btn => {
  btn.addEventListener('click', () => {
    if (btn.dataset.insert !== undefined) insert(btn.dataset.insert);
    else actions[btn.dataset.action]?.();
  });
});

// ===== Переключение режимов =====
function setMode(mode) {
  state.mode = mode;
  state.expr = '';
  document.getElementById('keypadStandard').classList.toggle('hidden', mode !== 'standard');
  document.getElementById('keypadProgrammer').classList.toggle('hidden', mode !== 'programmer');
  document.getElementById('basesPanel').classList.toggle('hidden', mode !== 'programmer');
  document.getElementById('btnStandard').classList.toggle('active', mode === 'standard');
  document.getElementById('btnProgrammer').classList.toggle('active', mode === 'programmer');
  render();
}
document.getElementById('btnStandard').addEventListener('click', () => setMode('standard'));
document.getElementById('btnProgrammer').addEventListener('click', () => setMode('programmer'));

// ===== Переключение системы счисления (клик по строке) =====
document.querySelectorAll('.base-row').forEach(row => {
  row.addEventListener('click', () => {
    const base = parseInt(row.querySelector('.base-name').dataset.base, 10);
    // конвертируем текущее значение в новую систему
    let v = 0;
    try { v = Math.trunc(evaluate(state.expr || '0')); } catch {}
    state.base = base;
    state.expr = v.toString(base).toUpperCase();
    document.querySelectorAll('.base-name').forEach(n =>
      n.classList.toggle('active', parseInt(n.dataset.base, 10) === base));
    render();
  });
});

// ===== Клавиатура =====
document.addEventListener('keydown', e => {
  if (/^[0-9]$/.test(e.key)) insert(e.key);
  else if (state.mode === 'programmer' && /^[a-fA-F]$/.test(e.key)) insert(e.key.toUpperCase());
  else if (['+', '-', '*', '/', '(', ')', '%'].includes(e.key)) insert(e.key === '*' ? '*' : e.key);
  else if (e.key === ',' || e.key === '.') { if (state.mode === 'standard') insert(','); }
  else if (e.key === 'Enter') { e.preventDefault(); doEquals(true); }
  else if (e.key === 'Backspace') actions.back();
  else if (e.key === 'Escape') actions.clear();
});

// ===== Старт =====
render();