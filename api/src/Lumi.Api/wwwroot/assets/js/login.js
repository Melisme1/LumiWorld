// Trang /dang-nhap/: tab Đăng nhập / Đăng ký. Kiểm tra đúng luật của server trước khi gửi,
// chống bấm gửi hai lần, xong thì quay về trang trong ?next= (chỉ đường dẫn nội bộ).
import { api, webLogin, getSession } from "./api.js?v=11";
import { ready, safeNext } from "./session.js?v=11";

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

function setStatus(text, isError) {
  status.textContent = text;
  status.classList.toggle("err", !!isError);
}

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
  $("authTitle").textContent = register ? "Đăng ký tài khoản mới" : "Đăng nhập tài khoản";
  document.title = (register ? "Đăng ký" : "Đăng nhập") + " — LumiWorld";
  $("confirmField").hidden = !register;
  $("birthField").hidden = !register;
  $("termsField").hidden = !register;
  confirmInput.required = register;
  $("usernameHint").hidden = !register;
  $("passwordHint").hidden = !register;
  passInput.autocomplete = register ? "new-password" : "current-password";
  submit.textContent = register ? "Tạo tài khoản LumiWorld" : "Đăng nhập ngay";
  $("switchRegisterRow").hidden = register;
  $("switchLoginRow").hidden = !register;
  for (const input of [userInput, passInput, confirmInput, birthSelect, termsBox]) markInvalid(input, false);
  setStatus("", false);

  // Giữ tab trên URL để tải lại trang vẫn đúng tab
  const url = new URL(location.href);
  if (register) url.searchParams.set("tab", "dang-ky");
  else url.searchParams.delete("tab");
  history.replaceState(null, "", url);

  if (focus) userInput.focus();
}

/** Trả câu báo lỗi đầu tiên (và đánh dấu ô sai), hoặc "" nếu hợp lệ. */
function validate() {
  const username = userInput.value.trim();
  const password = passInput.value;
  let message = "";

  const badUser = mode === "register" ? !USERNAME_RULE.test(username) : username.length === 0;
  markInvalid(userInput, badUser);
  if (badUser) {
    message = mode === "register"
      ? "Tên tài khoản dài 3–20 ký tự, chỉ gồm chữ không dấu, số và dấu gạch dưới (_)."
      : "Vui lòng nhập tên tài khoản.";
  }

  const badPass = mode === "register"
    ? password.length < PASSWORD_MIN || password.length > PASSWORD_MAX
    : password.length === 0;
  markInvalid(passInput, badPass);
  if (badPass && !message) {
    message = mode === "register" ? "Mật khẩu phải dài từ 8 đến 128 ký tự." : "Vui lòng nhập mật khẩu.";
  }

  const badConfirm = mode === "register" && confirmInput.value !== password;
  markInvalid(confirmInput, badConfirm);
  if (badConfirm && !message) message = "Mật khẩu xác nhận không khớp.";

  const year = Number(birthSelect.value);
  const badBirth = mode === "register" && !(year >= BIRTH_MIN && year <= THIS_YEAR);
  markInvalid(birthSelect, badBirth);
  if (badBirth && !message) message = "Vui lòng chọn năm sinh.";

  const badTerms = mode === "register" && !termsBox.checked;
  markInvalid(termsBox, badTerms);
  if (badTerms && !message) message = "Bạn cần đồng ý Điều khoản sử dụng và Chính sách bảo mật để tạo tài khoản.";

  return message;
}

async function onSubmit(event) {
  event.preventDefault();
  if (busy || getSession()) return;

  const problem = validate();
  if (problem) {
    setStatus(problem, true);
    const firstBad = form.querySelector('[aria-invalid="true"]');
    if (firstBad) firstBad.focus();
    return;
  }

  busy = true;
  submit.disabled = true;
  setStatus(mode === "login" ? "Đang đăng nhập..." : "Đang tạo tài khoản...", false);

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
    setStatus(mode === "login" ? "Đăng nhập thành công! Đang chuyển trang..." : "Tạo tài khoản thành công! Đang chuyển trang...", false);
    location.assign(next);
  } catch (error) {
    if (error.code === "USERNAME_TAKEN" || error.code === "USERNAME_INVALID") markInvalid(userInput, true);
    if (error.code === "PASSWORD_TOO_SHORT") markInvalid(passInput, true);
    if (error.code === "PASSWORD_MISMATCH") markInvalid(confirmInput, true);
    if (error.code === "BIRTH_YEAR_INVALID") markInvalid(birthSelect, true);
    if (error.code === "TERMS_NOT_ACCEPTED") markInvalid(termsBox, true);
    const pending = !!getSession();
    setStatus(pending ? "Chưa kiểm tra được phiên vừa đăng nhập. Hãy tải lại trang khi có mạng." : error.message, true);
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

// Đã đăng nhập sẵn (token còn hiệu lực) thì không cần ở trang này
ready.then(async (me) => {
  if (me) return location.replace(next);
  if (getSession()) {
    setStatus("Chưa kiểm tra được phiên hiện tại. Hãy tải lại trang khi kết nối ổn định.", true);
    submit.disabled = true;
    return;
  }
  try {
    await api("/health", { auth: false });
  } catch (error) {
    if (!busy && !status.textContent) setStatus(error.message, true);
  }
});
