namespace Attendance.Contracts
{
    public record LeaveApplicationDto(
        Guid Id,
        Guid EmployeeId,
        LeaveApplicationType Type,
        LeaveApplicationStatus Status,
        string? Reason,
        DateOnly StartDate,
        DateOnly EndDate,
        int Days, // 包含開始日和結束日
        Guid? ReviewerId,
        DateTimeOffset? ReviewedAt,
        string? RejectReason,
        // 版本（SQL Server rowversion），JSON 裡是 Base64 字串。修改時原封不動送回，用來偵測並行修改。
        // 注意：byte[] 以參考比較，所以兩個內容相同的 DTO 用 Equals 比較會是 false，測試時請逐一比較屬性。
        byte[] Version);
}
