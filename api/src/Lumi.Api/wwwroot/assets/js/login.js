// Trang /dang-nhap/: tab Đăng nhập / Đăng ký. Kiểm tra đúng luật của server trước khi gửi,
// chống bấm gửi hai lần, xong thì quay về trang trong ?next= (chỉ đường dẫn nội bộ).
import { api, webLogin, getSession } from "./api.js?v=30";
import { ready, safeNext } from "./session.js?v=30";
import { t, bind, say, onLang, lang } from "./i18n.js?v=30";

const $ = (id) => document.getElementById(id);

// Cùng luật với AuthEndpoints.cs (server) và AuthScreen.cs (game)
const USERNAME_RULE = /^[A-Za-z0-9_]{3,20}$/;
const PASSWORD_MIN = 8;
const PASSWORD_MAX = 128;
const BIRTH_MIN = 1900;
const ADULT_AGE = 18;
// Năm hiện tại theo giờ Việt Nam, giống server
const THIS_YEAR = Number(new Intl.DateTimeFormat("en", { year: "numeric", timeZone: "Asia/Ho_Chi_Minh" }).format(new Date()));

const params = new URLSearchParams(location.search);
const next = safeNext(params.get("next"));
/** Trang quay về có ?lang= cũ thì đổi theo ngôn ngữ đang chọn (người chơi có thể đã đổi ở trang đăng nhập). */
function withLang(path) {
  const url = new URL(path, location.origin);
  if (!url.searchParams.has("lang")) return path;
  url.searchParams.set("lang", lang());
  return url.pathname + url.search + url.hash;
}
let mode = params.get("tab") === "dang-ky" ? "register" : "login";
let busy = false;

const form = $("authForm");
const userInput = $("authUsername");
const passInput = $("authPassword");
const confirmInput = $("authConfirm");
const status = $("authStatus");
const submit = $("authSubmitBtn");
const birthSelect = $("authBirthYear");
const termsBox = $("authTerms");

// Năm sinh: từ năm nay về 1900
for (let year = THIS_YEAR; year >= BIRTH_MIN; year--) {
  const option = document.createElement("option");
  option.value = String(year);
  option.textContent = String(year);
  birthSelect.append(option);
}
birthSelect.addEventListener("change", () => {
  const year = Number(birthSelect.value);
  $("minorHint").hidden = !year || THIS_YEAR - year >= ADULT_AGE;
  markInvalid(birthSelect, false);
});
termsBox.addEventListener("change", () => markInvalid(termsBox, false));

/** render: () => chuỗi (tự đổi theo ngôn ngữ) hoặc null để xoá. */
function setStatus(render, isError) {
  bind(status, render);
  status.classList.toggle("err", !!isError);
}
const msg = (key) => () => t(key);

function markInvalid(input, invalid) {
  if (invalid) input.setAttribute("aria-invalid", "true");
  else input.removeAttribute("aria-invalid");
}

function setMode(newMode, focus) {
  mode = newMode;
  const register = mode === "register";
  for (const [id, active] of [["tabLogin", !register], ["tabRegister", register]]) {
    const tab = $(id);
    tab.classList.toggle("active", active);
    tab.setAttribute("aria-selected", String(active));
    tab.tabIndex = active ? 0 : -1;
  }
  renderTexts();
  $("confirmField").hidden = !register;
  $("birthField").hidden = !register;
  $("termsField").hidden = !register;
  confirmInput.required = register;
  $("usernameHint").hidden = !register;
  $("passwordHint").hidden = !register;
  passInput.autocomplete = register ? "new-password" : "current-password";
  $("switchRegisterRow").hidden = register;
  $("switchLoginRow").hidden = !register;
  for (const input of [userInput, passInput, confirmInput, birthSelect, termsBox]) markInvalid(input, false);
  setStatus(null, false);

  // Giữ tab trên URL để tải lại trang vẫn đúng tab
  const url = new URL(location.href);
  if (register) url.searchParams.set("tab", "dang-ky");
  else url.searchParams.delete("tab");
  history.replaceState(null, "", url);

  if (focus) userInput.focus();
}

/** Trả khoá câu báo lỗi đầu tiên (và đánh dấu ô sai), hoặc "" nếu hợp lệ. */
function validate() {
  const username = userInput.value.trim();
  const password = passInput.value;
  let message = "";

  const badUser = mode === "register" ? !USERNAME_RULE.test(username) : username.length === 0;
  markInvalid(userInput, badUser);
  if (badUser) message = mode === "register" ? "err.USERNAME_INVALID" : "login.need_username";

  const badPass = mode === "register"
    ? password.length < PASSWORD_MIN || password.length > PASSWORD_MAX
    : password.length === 0;
  markInvalid(passInput, badPass);
  if (badPass && !message) {
    message = mode === "register" ? "err.PASSWORD_TOO_SHORT" : "login.need_password";
  }

  const badConfirm = mode === "register" && confirmInput.value !== password;
  markInvalid(confirmInput, badConfirm);
  if (badConfirm && !message) message = "err.PASSWORD_MISMATCH";

  const year = Number(birthSelect.value);
  const badBirth = mode === "register" && !(year >= BIRTH_MIN && year <= THIS_YEAR);
  markInvalid(birthSelect, badBirth);
  if (badBirth && !message) message = "login.need_birth";

  const badTerms = mode === "register" && !termsBox.checked;
  markInvalid(termsBox, badTerms);
  if (badTerms && !message) message = "err.TERMS_NOT_ACCEPTED";

  return message;
}

async function onSubmit(event) {
  event.preventDefault();
  if (busy || getSession()) return;

  const problem = validate();
  if (problem) {
    setStatus(msg(problem), true);
    const firstBad = form.querySelector('[aria-invalid="true"]');
    if (firstBad) firstBad.focus();
    return;
  }

  busy = true;
  submit.disabled = true;
  setStatus(msg(mode === "login" ? "login.signing_in" : "login.creating"), false);

  const username = userInput.value.trim();
  const password = passInput.value;
  try {
    const body = mode === "login" ? { username, password } : {
      username, password, confirmPassword: confirmInput.value,
      birthYear: Number(birthSelect.value), acceptTerms: termsBox.checked
    };
    await webLogin(mode, body);
    passInput.value = "";
    confirmInput.value = "";
    setStatus(msg(mode === "login" ? "login.signed_in" : "login.created"), false);
    location.assign(withLang(next));
  } catch (error) {
    if (error.code === "USERNAME_TAKEN" || error.code === "USERNAME_INVALID") markInvalid(userInput, true);
    if (error.code === "PASSWORD_TOO_SHORT") markInvalid(passInput, true);
    if (error.code === "PASSWORD_MISMATCH") markInvalid(confirmInput, true);
    if (error.code === "BIRTH_YEAR_INVALID") markInvalid(birthSelect, true);
    if (error.code === "TERMS_NOT_ACCEPTED") markInvalid(termsBox, true);
    const pending = !!getSession();
    setStatus(pending ? msg("login.pending") : () => error.message, true);
    busy = false;
    submit.disabled = pending;
  }
}

$("tabLogin").addEventListener("click", () => setMode("login", true));
$("tabRegister").addEventListener("click", () => setMode("register", true));
for (const id of ["tabLogin", "tabRegister"]) {
  $(id).addEventListener("keydown", (event) => {
    if (event.key === "ArrowRight" || event.key === "ArrowLeft") {
      setMode(mode === "login" ? "register" : "login", false);
      $(mode === "login" ? "tabLogin" : "tabRegister").focus();
    }
  });
}
$("switchToRegister").addEventListener("click", () => setMode("register", true));
$("switchToLogin").addEventListener("click", () => setMode("login", true));
form.addEventListener("submit", onSubmit);
setMode(mode, false);
onLang(renderTexts);

// Tiêu đề, nút gửi và tên tab trình duyệt theo tab đang chọn (gọi lại khi đổi ngôn ngữ)
function renderTexts() {
  const register = mode === "register";
  $("authTitle").textContent = t(register ? "login.title_register" : "login.title_login");
  submit.textContent = t(register ? "login.submit_register" : "login.submit_login");
  document.title = t(register ? "nav.register" : "nav.login") + " — LumiWorld";
}

// Đã đăng nhập sẵn (token còn hiệu lực) thì không cần ở trang này
ready.then(async (me) => {
  if (me) return location.replace(withLang(next));
  if (getSession()) {
    setStatus(msg("login.check_failed"), true);
    submit.disabled = true;
    return;
  }
  try {
    await api("/health", { auth: false });
  } catch (error) {
    if (!busy && !status.textContent) setStatus(() => error.message, true);
  }
});
