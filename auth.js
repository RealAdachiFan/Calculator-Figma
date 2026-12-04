// ===== Утилиты =====
const $ = id => document.getElementById(id);
const emailRe = /^[^\s@]+@[^\s@]+\.[^\s@]+$/;

function showError(msg) {
  const el = $('errorMsg');
  if (msg) el.textContent = msg;
  el.classList.add('visible');
}
function hideError() { $('errorMsg').classList.remove('visible'); }

// ===== Вход =====
if ($('loginForm')) {
  $('loginForm').addEventListener('submit', e => {
    e.preventDefault();
    hideError();
    const login = $('login').value.trim();
    const pass = $('password').value;
    // МОК: любой непустой логин + пароль >= 6 символов
    if (!login || pass.length < 6) { showError('Неверный логин или пароль'); return; }
    sessionStorage.setItem('user', login);
    location.href = 'calculator.html';
  });
}

// ===== Регистрация =====
if ($('registerForm')) {
  $('registerForm').addEventListener('submit', e => {
    e.preventDefault();
    hideError();
    if (!emailRe.test($('email').value.trim())) { showError('Введите корректный E-mail'); return; }
    if (!$('login').value.trim()) { showError('Введите логин'); return; }
    if ($('password').value.length < 6) { showError('Пароль должен иметь 6 или более символов'); return; }
    sessionStorage.setItem('user', $('login').value.trim());
    location.href = 'calculator.html';
  });
}

// ===== Восстановление: шаг 1 =====
if ($('recoverEmailForm')) {
  $('recoverEmailForm').addEventListener('submit', e => {
    e.preventDefault();
    hideError();
    const email = $('email').value.trim();
    if (!emailRe.test(email)) { showError('Введите корректный E-mail'); return; }
    sessionStorage.setItem('recoverEmail', email);
    location.href = 'recover-code.html';
  });
}

// ===== Восстановление: шаг 2 =====
if ($('recoverCodeForm')) {
  $('recoverCodeForm').addEventListener('submit', e => {
    e.preventDefault();
    hideError();
    // МОК: правильный код — 123456
    if ($('code').value.trim() !== '123456') { showError('Данный код не существует'); return; }
    sessionStorage.setItem('user', sessionStorage.getItem('recoverEmail') || 'user');
    location.href = 'calculator.html';
  });
  $('resendLink').addEventListener('click', e => {
    e.preventDefault();
    hideError();
    alert('Код отправлен повторно (мок). Тестовый код: 123456');
  });
}