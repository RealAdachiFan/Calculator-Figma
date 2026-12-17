import { ChangeDetectionStrategy, Component, signal } from '@angular/core';
import { Router } from '@angular/router';
import { PageTitleService } from '../../shared/page-title';

@Component({
  selector: 'app-register',
  templateUrl: './register.html',
  styleUrl: './register.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Register {
  readonly email = signal('');
  readonly login = signal('');
  readonly password = signal('');
  readonly error = signal('');
  readonly success = signal('');

  constructor(
    private readonly pageTitle: PageTitleService,
    private readonly router: Router,
  ) {
    this.pageTitle.set('Калькулятор');
  }

  protected setField(field: 'email' | 'login' | 'password', value: string): void {
    if (field === 'email') {
      this.email.set(value);
    } else if (field === 'login') {
      this.login.set(value);
    } else {
      this.password.set(value);
    }
    this.error.set('');
  }

  protected submit(): void {
    // после успешного «создания» кнопка ведёт на страницу входа
    if (this.success()) {
      this.router.navigateByUrl('/login');
      return;
    }

    const email = this.email().trim();
    if (!/^[^\s@]+@[^\s@]+\.[^\s@]{2,}$/.test(email)) {
      this.error.set('Введите корректный E-mail');
      return;
    }
    if (!this.login().trim()) {
      this.error.set('Введите логин');
      return;
    }
    if (this.password().length < 6) {
      this.error.set('Пароль должен иметь 6 или более символов');
      return;
    }

    // TODO: заменить на HTTP-запрос к .NET API (POST /api/auth/register)
    this.success.set('Аккаунт успешно создан! Теперь войдите.');
  }
}
