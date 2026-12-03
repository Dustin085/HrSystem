using Attendance.Contracts;
using System.ComponentModel.DataAnnotations;

namespace Attendance.Core
{
    // PUT：整筆取代，所有欄位都要送。Reason 送 null 代表清除理由（事假不允許）。
    // 宣告成 nullable 的理由同 CreateLeaveApplicationRequest。
    // 員工不能修改，所以沒有 EmployeeId；要換員工請撤回後重新建立。
    public sealed record UpdateLeaveApplicationRequest(
        [Required] LeaveApplicationType? Type,
        [Required] DateOnly? Start,
        [Required] DateOnly? End,
        [StringLength(LeaveApplicationConstraints.MaxReasonLength)] string? Reason,
        // 版本的說明見 ApproveLeaveApplicationRequest
        [Required, Length(8, 8)] byte[] Version);
}
