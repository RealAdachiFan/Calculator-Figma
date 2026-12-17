import { Injectable, signal } from '@angular/core';

/** Заголовок страницы в верхней панели (как серая подпись на скриншотах). */
@Injectable({ providedIn: 'root' })
export class PageTitleService {
  readonly title = signal('Калькулятор');

  set(value: string): void {
    this.title.set(value);
  }
}
