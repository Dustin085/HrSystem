using Attendance.Contracts;
using System.ComponentModel.DataAnnotations;

namespace Attendance.Core
{
    public sealed record RejectLeaveApplicationRequest(
        [Required] Guid? ReviewerId,
        // [Required] 對字串預設也會擋下空字串和只有空白的字串，和 entity 的 ThrowIfNullOrWhiteSpace 一致
        [Required, StringLength(LeaveApplicationConstraints.MaxRejectReasonLength)] string RejectReason,
        // 版本的說明見 ApproveLeaveApplicationRequest
        [Required, Length(8, 8)] byte[] Version);
}
