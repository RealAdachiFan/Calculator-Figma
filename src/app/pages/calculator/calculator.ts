import { ChangeDetectionStrategy, Component, computed, signal } from '@angular/core';
import { PageTitleService } from '../../shared/page-title';

export type Mode = 'normal' | 'program';
export type Base = 'HEX' | 'DEC' | 'OCT' | 'BIN';
export type KeyType = 'fn' | 'num' | 'warn' | 'eq';

export interface KeyDef {
  label: string;
  type: KeyType;
  action: string;
  value?: string;
}

export interface HistoryItem {
  expr: string;
  result: string;
}

const RADIX: Record<Base, number> = { HEX: 16, DEC: 10, OCT: 8, BIN: 2 };
const MAX_LEN = 15;

@Component({
  selector: 'app-calculator',
  templateUrl: './calculator.html',
  styleUrl: './calculator.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Calculator {
  readonly mode = signal<Mode>('normal');
  readonly display = signal('');
  readonly history = signal<HistoryItem[]>([]);
  readonly activeBase = signal<Base>('HEX');
  readonly bases: Base[] = ['HEX', 'DEC', 'OCT', 'BIN'];

  protected readonly keys = computed(() =>
    this.mode() === 'normal' ? Calculator.normalKeys : Calculator.programKeys,
  );

  // --- состояние выражения ---
  /** Вводимое сейчас число (строка в активной системе счисления). */
  private current = '0';
  private previous: number | null = null;
  private operator: string | null = null;
  private justEvaluated = false;
  /** Введено ли сейчас число (иначе дисплей пустой, как на макете). */
  private touched = false;

  constructor(private readonly pageTitle: PageTitleService) {
    this.pageTitle.set('Обычный Калькулятор');
  }

  /* ================= Клавиши ================= */

  protected static readonly normalKeys: KeyDef[][] = [
    [
      { label: '%', type: 'fn', action: 'percent' },
      { label: 'CE', type: 'fn', action: 'ce' },
      { label: 'C', type: 'fn', action: 'clear' },
      { label: '←', type: 'fn', action: 'back' },
    ],
    [
      { label: '1/x', type: 'fn', action: 'invert' },
      { label: 'x²', type: 'fn', action: 'square' },
      { label: '√x', type: 'fn', action: 'sqrt' },
      { label: '÷', type: 'fn', action: 'op', value: '÷' },
    ],
    [
      { label: '1', type: 'num', action: 'digit' },
      { label: '2', type: 'num', action: 'digit' },
      { label: '3', type: 'num', action: 'digit' },
      { label: '=', type: 'fn', action: 'equals' },
    ],
    [
      { label: '4', type: 'num', action: 'digit' },
      { label: '5', type: 'num', action: 'digit' },
      { label: '6', type: 'num', action: 'digit' },
      { label: '-', type: 'fn', action: 'op', value: '-' },
    ],
    [
      { label: '7', type: 'num', action: 'digit' },
      { label: '8', type: 'num', action: 'digit' },
      { label: '9', type: 'num', action: 'digit' },
      { label: '+', type: 'fn', action: 'op', value: '+' },
    ],
    [
      { label: '+/−', type: 'warn', action: 'sign' },
      { label: '0', type: 'num', action: 'digit' },
      { label: ',', type: 'warn', action: 'comma' },
      { label: '=', type: 'eq', action: 'equals' },
    ],
  ];

  protected static readonly programKeys: KeyDef[][] = [
    [
      { label: 'A', type: 'fn', action: 'hex' },
      { label: '<<', type: 'fn', action: 'shl' },
      { label: '>>', type: 'fn', action: 'shr' },
      { label: 'C', type: 'fn', action: 'clear' },
      { label: '←', type: 'fn', action: 'back' },
    ],
    [
      { label: 'B', type: 'fn', action: 'hex' },
      { label: '(', type: 'fn', action: 'noop' },
      { label: ')', type: 'fn', action: 'noop' },
      { label: '%', type: 'fn', action: 'percent' },
      { label: '÷', type: 'fn', action: 'op', value: '÷' },
    ],
    [
      { label: 'C', type: 'fn', action: 'clear' },
      { label: '1', type: 'num', action: 'digit' },
      { label: '2', type: 'num', action: 'digit' },
      { label: '3', type: 'num', action: 'digit' },
      { label: '=', type: 'fn', action: 'equals' },
    ],
    [
      { label: 'D', type: 'fn', action: 'hex' },
      { label: '4', type: 'num', action: 'digit' },
      { label: '5', type: 'num', action: 'digit' },
      { label: '6', type: 'num', action: 'digit' },
      { label: '-', type: 'fn', action: 'op', value: '-' },
    ],
    [
      { label: 'E', type: 'fn', action: 'hex' },
      { label: '7', type: 'num', action: 'digit' },
      { label: '8', type: 'num', action: 'digit' },
      { label: '9', type: 'num', action: 'digit' },
      { label: '+', type: 'fn', action: 'op', value: '+' },
    ],
    [
      { label: 'F', type: 'fn', action: 'hex' },
      { label: '+/−', type: 'warn', action: 'noop' },
      { label: '0', type: 'num', action: 'digit' },
      { label: ',', type: 'warn', action: 'noop' },
      { label: '=', type: 'eq', action: 'equals' },
    ],
  ];

  protected onKey(k: KeyDef): void {
    if (this.mode() === 'normal') {
      this.normalKey(k);
    } else {
      this.programKey(k);
    }
  }

  protected setMode(mode: Mode): void {
    if (this.mode() === mode) {
      return;
    }
    this.mode.set(mode);
    this.resetAll();
    this.pageTitle.set(mode === 'normal' ? 'Обычный Калькулятор' : 'Программный Калькулятор');
  }

  protected switchBase(base: Base): void {
    if (this.activeBase() === base) {
      return;
    }
    const value = this.programValue();
    this.activeBase.set(base);
    if (this.touched) {
      this.current = value.toString(RADIX[base]);
    }
    this.refresh();
  }

  /** Значение текущего числа в выбранной системе счисления (для полей HEX/DEC/OCT/BIN). */
  protected baseValue(base: Base): string {
    if (!this.touched) {
      return '';
    }
    return this.programValue().toString(RADIX[base]).toUpperCase();
  }

  /* ================= Обычный режим ================= */

  private normalKey(k: KeyDef): void {
    if (k.action === 'digit') {
      this.inputDigit(k.label);
      return;
    }
    switch (k.action) {
      case 'comma':
        this.inputComma();
        break;
      case 'sign':
        this.toggleSign();
        break;
      case 'ce':
        this.clearEntry();
        break;
      case 'clear':
        this.resetAll();
        break;
      case 'back':
        this.back();
        break;
      case 'percent':
        this.percent();
        break;
      case 'invert':
        this.invert();
        break;
      case 'square':
        this.square();
        break;
      case 'sqrt':
        this.sqrt();
        break;
      case 'op':
        this.chooseOp(k.value ?? '');
        break;
      case 'equals':
        this.equals();
        break;
    }
  }

  private inputDigit(d: string): void {
    if (this.justEvaluated) {
      this.resetChain();
    }
    if (this.current.replace(/[-.]/g, '').length >= MAX_LEN) {
      return;
    }
    if (this.current === '0') {
      this.current = d;
    } else if (this.current === '-0') {
      this.current = '-' + d;
    } else {
      this.current += d;
    }
    this.touched = true;
    this.refresh();
  }

  private inputComma(): void {
    if (this.justEvaluated) {
      this.resetChain();
    }
    if (this.current === '') {
      this.current = '0';
    }
    if (!this.current.includes('.')) {
      this.current += '.';
    }
    this.touched = true;
    this.refresh();
  }

  private toggleSign(): void {
    if (!this.touched || this.current === '0' || this.current === '') {
      return;
    }
    this.current = this.current.startsWith('-') ? this.current.slice(1) : '-' + this.current;
    this.refresh();
  }

  private clearEntry(): void {
    this.current = '0';
    this.touched = false;
    this.justEvaluated = false;
    this.refresh();
  }

  private back(): void {
    if (this.justEvaluated || !this.touched) {
      return;
    }
    let s = this.current.slice(0, -1);
    if (s === '' || s === '-' || s === '-0') {
      s = '0';
      this.touched = false;
    }
    this.current = s;
    this.refresh();
  }

  private percent(): void {
    const v = parseFloat(this.current || '0') / 100;
    this.current = String(v);
    this.touched = true;
    this.justEvaluated = true;
    this.refresh();
  }

  private invert(): void {
    const v = parseFloat(this.current || '0');
    if (v === 0) {
      this.showError();
      return;
    }
    this.current = String(1 / v);
    this.touched = true;
    this.justEvaluated = true;
    this.refresh();
  }

  private square(): void {
    const v = parseFloat(this.current || '0');
    this.current = String(v * v);
    this.touched = true;
    this.justEvaluated = true;
    this.refresh();
  }

  private sqrt(): void {
    const v = parseFloat(this.current || '0');
    if (v < 0) {
      this.showError();
      return;
    }
    this.current = String(Math.sqrt(v));
    this.touched = true;
    this.justEvaluated = true;
    this.refresh();
  }

  private chooseOp(op: string): void {
    const v = parseFloat(this.current || '0');
    if (this.previous === null || this.operator === null || this.justEvaluated) {
      this.previous = v;
    } else {
      const r = this.compute(this.previous, this.operator, v);
      if (!Number.isFinite(r)) {
        this.showError();
        return;
      }
      this.previous = r;
    }
    this.operator = op;
    this.current = '';
    this.touched = false;
    this.justEvaluated = false;
    this.refresh();
  }

  private equals(): void {
    if (this.previous === null || this.operator === null) {
      return;
    }
    const v = this.current === '' ? this.previous : parseFloat(this.current);
    const r = this.compute(this.previous, this.operator, v);
    const a = this.fmt(this.previous);
    const b = this.fmt(v);
    if (!Number.isFinite(r)) {
      this.pushHistory(`${a} ${this.operator} ${b}`, 'Ошибка');
      this.showError();
      return;
    }
    this.pushHistory(`${a} ${this.operator} ${b}`, this.fmt(r));
    this.current = String(r);
    this.touched = true;
    this.justEvaluated = true;
    this.previous = null;
    this.operator = null;
    this.display.set(this.fmt(r));
  }

  /* ================= Программный режим ================= */

  private programKey(k: KeyDef): void {
    if (k.action === 'digit' || k.action === 'hex') {
      this.programDigit(k.label);
      return;
    }
    switch (k.action) {
      case 'shl':
        this.shift(true);
        break;
      case 'shr':
        this.shift(false);
        break;
      case 'clear':
        this.resetAll();
        break;
      case 'back':
        this.programBack();
        break;
      case 'percent':
        this.programPercent();
        break;
      case 'op':
        this.programOp(k.value ?? '');
        break;
      case 'equals':
        this.programEquals();
        break;
      default:
        break; // ( ) , +/− — в программном режиме не используются
    }
  }

  private programDigit(d: string): void {
    if (this.justEvaluated) {
      this.resetChain();
    }
    const val = parseInt(d, 16);
    // цифры, не входящие в активную систему счисления, игнорируем
    if (this.activeBase() !== 'HEX' && val >= RADIX[this.activeBase()]) {
      return;
    }
    if (this.current.length >= MAX_LEN) {
      return;
    }
    this.current = this.current === '0' ? d : this.current + d;
    this.touched = true;
    this.refresh();
  }

  private programBack(): void {
    if (this.justEvaluated || !this.touched) {
      return;
    }
    let s = this.current.slice(0, -1);
    if (s === '' || s === '0') {
      s = '';
      this.touched = false;
    }
    this.current = s;
    this.refresh();
  }

  /** Сдвиг на 4 бита: << — умножение на 16, >> — целочисленное деление на 16. */
  private shift(left: boolean): void {
    const v = this.programValue();
    const nv = left ? v * 16 : Math.floor(v / 16);
    this.current = nv.toString(RADIX[this.activeBase()]);
    this.touched = true;
    this.justEvaluated = true;
    this.refresh();
  }

  private programPercent(): void {
    const v = Math.floor(this.programValue() / 100);
    this.current = v.toString(RADIX[this.activeBase()]);
    this.touched = true;
    this.justEvaluated = true;
    this.refresh();
  }

  private programOp(op: string): void {
    const v = this.programValue();
    if (this.previous === null || this.operator === null || this.justEvaluated) {
      this.previous = v;
    } else {
      const r = this.compute(this.previous, this.operator, v, true);
      if (!Number.isFinite(r)) {
        this.showError();
        return;
      }
      this.previous = r;
    }
    this.operator = op;
    this.current = '';
    this.touched = false;
    this.justEvaluated = false;
    this.refresh();
  }

  private programEquals(): void {
    if (this.previous === null || this.operator === null) {
      return;
    }
    const base = this.activeBase();
    const v = this.current === '' ? this.previous : this.programValue();
    const r = this.compute(this.previous, this.operator, v, true);
    const a = this.programStr(this.previous, base);
    const b = this.programStr(v, base);
    if (!Number.isFinite(r)) {
      this.pushHistory(`${a} ${this.operator} ${b}`, 'Ошибка');
      this.showError();
      return;
    }
    this.pushHistory(`${a} ${this.operator} ${b}`, this.programStr(r, base));
    this.current = this.programStr(r, base);
    this.touched = true;
    this.justEvaluated = true;
    this.previous = null;
    this.operator = null;
    this.display.set(this.programStr(r, base));
  }

  /* ================= Общие механизмы ================= */

  private programValue(): number {
    return parseInt(this.current, RADIX[this.activeBase()]) || 0;
  }

  private programStr(v: number, base: Base): string {
    return v.toString(RADIX[base]).toUpperCase();
  }

  private compute(a: number, op: string, b: number, program = false): number {
    switch (op) {
      case '+':
        return a + b;
      case '-':
        return a - b;
      case '×':
        return a * b;
      case '÷':
        if (b === 0) {
          return Infinity;
        }
        return program ? Math.trunc(a / b) : a / b;
      default:
        return b;
    }
  }

  private resetAll(): void {
    this.current = '0';
    this.previous = null;
    this.operator = null;
    this.justEvaluated = false;
    this.touched = false;
    this.display.set('');
  }

  private resetChain(): void {
    this.previous = null;
    this.operator = null;
    this.current = '0';
    this.justEvaluated = false;
    this.touched = false;
  }

  private showError(): void {
    this.current = '0';
    this.previous = null;
    this.operator = null;
    this.justEvaluated = true;
    this.touched = false;
    this.display.set('Ошибка');
  }

  private pushHistory(expr: string, result: string): void {
    this.history.update((items) => [{ expr, result }, ...items].slice(0, 50));
  }

  /** Перерисовка дисплея с учётом режима и активного оператора. */
  private refresh(): void {
    if (this.mode() !== 'normal') {
      const base = this.activeBase();
      let s: string;
      if (this.previous !== null && this.operator !== null) {
        const tail = this.touched ? this.programStr(this.programValue(), base) : '';
        s = `${this.programStr(this.previous, base)} ${this.operator}${tail ? ' ' + tail : ''}`;
      } else {
        s = this.touched ? this.programStr(this.programValue(), base) : '';
      }
      this.display.set(s);
      return;
    }

    let s: string;
    if (this.previous !== null && this.operator !== null) {
      const tail =
        this.current === '' || this.current === '0' ? '' : this.current.replace('.', ',');
      s = `${this.fmt(this.previous)} ${this.operator}${tail ? ' ' + tail : ''}`;
    } else {
      s = this.touched ? this.current.replace('.', ',') : '';
    }
    this.display.set(s);
  }

  /** Число для дисплея/истории: без «плавающих» хвостов, запятая как разделитель. */
  private fmt(n: number): string {
    if (!Number.isFinite(n)) {
      return 'Ошибка';
    }
    const r = parseFloat(n.toPrecision(12));
    return String(r).replace('.', ',');
  }
}
