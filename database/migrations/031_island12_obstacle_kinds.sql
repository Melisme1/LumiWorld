-- Thăm đảo: mỗi đảo gửi được thiên tai riêng của đảo đó (khớp DisasterCatalog phía game):
--   Đảo đầu:   Mưa giông (RainSquall), Hạn hán (Drought), Cháy rừng (ForestFire)
--   Đảo Wet:   Sương ẩm (DampMist), Lốc xoáy (Cyclone), Giông bão nhiệt đới (MonsoonTempest)
--   Ember Dune: Bão cát, Sóng nhiệt, Núi lửa phun · Frostveil: Gió rét, Bão tuyết, Mưa đá
-- 030 đã chạy trên database thật nên không sửa 030; file này thêm 4 loại của hai đảo đầu.
-- Chỉ đổi khi còn đúng giá trị mặc định của 030 hoặc của 010; danh sách admin đã tự chọn giữ nguyên.
-- Chạy lại không đổi gì thêm. Admin đổi ở /admin (obstacle.allowedKinds).
update game_config
set value = 'RainSquall,Drought,ForestFire,DampMist,Cyclone,MonsoonTempest,Sandstorm,Heatwave,VolcanicEruption,FrostGale,Blizzard,Hailstorm', updated_at = now()
where key = 'obstacle.allowedKinds'
  and value in ('ForestFire,Cyclone,Sandstorm,Heatwave,VolcanicEruption,FrostGale,Blizzard,Hailstorm', 'ForestFire,Cyclone');
