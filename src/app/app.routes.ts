import { Routes } from '@angular/router';
import { Calculator } from './pages/calculator/calculator';
import { Login } from './pages/login/login';
import { Register } from './pages/register/register';
import { Recovery } from './pages/recovery/recovery';
import { RecoveryCode } from './pages/recovery-code/recovery-code';

export const routes: Routes = [
  { path: '', component: Calculator, title: 'Калькулятор' },
  { path: 'login', component: Login, title: 'Вход' },
  { path: 'register', component: Register, title: 'Регистрация' },
  { path: 'recovery', component: Recovery, title: 'Восстановление' },
  { path: 'recovery-code', component: RecoveryCode, title: 'Восстановление' },
  { path: '**', redirectTo: '' },
];
