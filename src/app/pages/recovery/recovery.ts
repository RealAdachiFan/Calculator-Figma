import { ChangeDetectionStrategy, Component, signal } from '@angular/core';
import { Router } from '@angular/router';
import { PageTitleService } from '../../shared/page-title';
import { RecoveryState } from '../../shared/recovery-state';

@Component({
  selector: 'app-recovery',
  templateUrl: './recovery.html',
  styleUrl: './recovery.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Recovery {
  readonly email = signal('');
  readonly error = signal('');

  constructor(
    private readonly pageTitle: PageTitleService,
    private readonly recovery: RecoveryState,
    private readonly router: Router,
  ) {
    this.pageTitle.set('Восстановление');
  }

  protected setEmail(value: string): void {
    this.email.set(value);
    this.error.set('');
  }

  protected submit(): void {
    const email = this.email().trim();
    if (!/^[^\s@]+@[^\s@]+\.[^\s@]{2,}$/.test(email)) {
      this.error.set('Введите корректный E-mail');
      return;
    }

    // TODO: заменить на HTTP-запрос к .NET API (POST /api/auth/recovery)
    this.recovery.setRequest(email);
    this.router.navigateByUrl('/recovery-code');
  }

  protected cancel(): void {
    this.router.navigateByUrl('/login');
  }
}
