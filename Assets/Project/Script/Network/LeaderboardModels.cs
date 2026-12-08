using System;
using System.Collections.Generic;

// Bảng xếp hạng (/api/v1/leaderboards). Tên trường camelCase khớp JSON của server.

[Serializable]
public class LeaderboardEntryDto
{
    public long rank;
    public string playerId;
    public string displayName;
    public long score;
    public bool isMe;
}

[Serializable]
public class LeaderboardResponse
{
    public string board;
    public string name;
    public string scoreLabel;
    public long total;
    public List<LeaderboardEntryDto> items = new List<LeaderboardEntryDto>();
    // Server gửi null khi mình chưa có điểm; JsonUtility vẫn tạo object rỗng nên xem playerId để biết
    public LeaderboardEntryDto me;
    public List<LeaderboardEntryDto> around = new List<LeaderboardEntryDto>();

    public bool HasMe => me != null && !string.IsNullOrEmpty(me.playerId);
}
