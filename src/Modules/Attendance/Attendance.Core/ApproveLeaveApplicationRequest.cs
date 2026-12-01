using System.ComponentModel.DataAnnotations;

namespace Attendance.Core
{
    public sealed record ApproveLeaveApplicationRequest(
        [Required] Guid? ReviewerId);
}
