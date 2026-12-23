-- Thăm đảo: ngoài Cháy rừng và Lốc xoáy (đảo đầu, đảo Wet) cho gửi cả thiên tai riêng của Ember Dune
-- (Bão cát, Sóng nhiệt, Núi lửa phun) và Frostveil (Gió rét, Bão tuyết, Mưa đá). Client chỉ hiện các thẻ
-- hợp với đảo đang xem; máy chủ cũng từ chối thiên tai không hợp đảo của ô đích. Tên trùng DisasterKind phía client.
-- Chỉ đổi khi còn giá trị mặc định; danh sách admin đã tự chọn (ví dụ chỉ một loại) giữ nguyên. Admin đổi ở /admin (obstacle.allowedKinds).
update game_config
set value = 'ForestFire,Cyclone,Sandstorm,Heatwave,VolcanicEruption,FrostGale,Blizzard,Hailstorm', updated_at = now()
where key = 'obstacle.allowedKinds' and value in ('ForestFire,Cyclone', 'Cyclone,ForestFire');
