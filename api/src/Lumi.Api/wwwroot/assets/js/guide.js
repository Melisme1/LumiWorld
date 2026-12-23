// Trang /huong-dan/: thanh tài khoản + hướng dẫn tương tác (dùng chung với trang chủ).
import "./session.js?v=11";
import { initTutorial } from "./tutorial.js?v=24";

initTutorial(document.getElementById("tutorialTabs"), document.getElementById("tutorialGrid"));