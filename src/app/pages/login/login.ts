import { ChangeDetectionStrategy, Component, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { PageTitleService } from '../../shared/page-title';

@Component({
  selector: 'app-login',
  imports: [RouterLink],
  templateUrl: './login.html',
  styleUrl: './login.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Login {
  readonly login = signal('');
  readonly password = signal('');
  readonly error = signal('');

  constructor(private readonly pageTitle: PageTitleService) {
    this.pageTitle.set('Калькулятор');
  }

  protected setField(field: 'login' | 'password', value: string): void {
    if (field === 'login') {
      this.login.set(value);
    } else {
      this.password.set(value);
    }
    this.error.set('');
  }

  protected submit(): void {
    // TODO: заменить на HTTP-запрос к .NET API (POST /api/auth/login)
    this.error.set('Неверный логин или пароль');
  }
}
