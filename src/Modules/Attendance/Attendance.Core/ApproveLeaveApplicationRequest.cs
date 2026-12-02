using System.ComponentModel.DataAnnotations;

namespace Attendance.Core
{
    public sealed record ApproveLeaveApplicationRequest(
        [Required] Guid? ReviewerId,
        // 客戶端查詢時拿到的版本（JSON 裡是 Base64 字串），原封不動送回，確認核准的是使用者看到的內容。
        // SQL Server 的 rowversion 固定是 8 個 byte；長度不對一定是格式錯誤，回傳 400 而不是 409。
        [Required, Length(8, 8)] byte[] Version);
}
