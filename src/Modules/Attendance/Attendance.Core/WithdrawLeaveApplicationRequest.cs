using System.ComponentModel.DataAnnotations;

namespace Attendance.Core
{
    public sealed record WithdrawLeaveApplicationRequest(
        // 版本的說明見 ApproveLeaveApplicationRequest
        [Required, Length(8, 8)] byte[] Version);
}
