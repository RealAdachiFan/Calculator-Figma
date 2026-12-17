import { Injectable, signal } from '@angular/core';

/**
 * Состояние сценария «Восстановление пароля».
 *
 * GUI-стадия: код генерируется локально и показывается в демо-подсказке.
 * TODO: заменить на HTTP-запросы к .NET API (POST /api/auth/recovery).
 */
@Injectable({ providedIn: 'root' })
export class RecoveryState {
  readonly email = signal('');

  private code = '';

  setRequest(email: string): void {
    this.email.set(email);
    this.code = this.generateCode();
  }

  resend(): void {
    this.code = this.generateCode();
  }

  get demoCode(): string {
    return this.code;
  }

  hasEmail(): boolean {
    return this.email() !== '';
  }

  private generateCode(): string {
    return String(Math.floor(100000 + Math.random() * 900000));
  }
}
