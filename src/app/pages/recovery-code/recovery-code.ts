import { ChangeDetectionStrategy, Component, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { PageTitleService } from '../../shared/page-title';
import { RecoveryState } from '../../shared/recovery-state';

@Component({
  selector: 'app-recovery-code',
  imports: [RouterLink],
  templateUrl: './recovery-code.html',
  styleUrl: './recovery-code.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class RecoveryCode {
  readonly code = signal('');
  readonly error = signal('');
  readonly info = signal('');

  constructor(
    readonly state: RecoveryState,
    private readonly router: Router,
    private readonly pageTitle: PageTitleService,
  ) {
    this.pageTitle.set('Восстановление');
  }

  protected setCode(value: string): void {
    this.code.set(value);
    this.error.set('');
  }

  protected submit(): void {
    if (this.code().trim() === this.state.demoCode) {
      // TODO: запросить сброс пароля у .NET API (POST /api/auth/recovery/confirm)
      this.router.navigateByUrl('/login');
    } else {
      this.error.set('Данный код не существует');
    }
  }

  protected sendAgain(): void {
    this.state.resend();
    this.error.set('');
    this.info.set('Код отправлен повторно');
  }

  protected cancel(): void {
    this.router.navigateByUrl('/login');
  }

  /** Демо-режим: код показывается в подсказке, пока не подключён бэкенд. */
  protected demoCode(): string {
    return this.state.demoCode;
  }
}
