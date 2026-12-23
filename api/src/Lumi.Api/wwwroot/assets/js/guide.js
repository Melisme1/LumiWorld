// Trang /huong-dan/: thanh tài khoản + hướng dẫn tương tác (dùng chung với trang chủ).
import "./session.js?v=30";
import { initTutorial } from "./tutorial.js?v=30";

initTutorial(document.getElementById("tutorialTabs"), document.getElementById("tutorialGrid"));