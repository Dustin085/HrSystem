namespace Attendance.Core
{
    public enum UpdateLeaveApplicationError
    {
        // 依照 UpdateAsync 的檢查順序排列
        LeaveApplicationNotFound,
        // 使用者開啟後申請已被修改。LeaveApplicationNotFound 之後先比對版本，儲存時也會再檢查一次
        // （原因見 ApproveLeaveApplicationError）
        ConcurrencyConflict,
        InvalidStatus, // 只有草稿或已退回的申請可以修改

        // 以下和 CreateLeaveApplicationError 相同
        UnknownLeaveType,
        InvalidDateRange, // 結束日早於開始日
        PersonalLeaveWithoutReason,
        ExceedMaxPersonalLeaveDays,
        EmployeeNotFound, // 申請上的員工找不到（資料不一致），不是使用者輸入的值
        EmployeeNotEmployedOnDateRange, // 請假的某一日員工不在職
        // 沒有 Overlapping：同 CreateLeaveApplicationError，送出時才檢查
    }
}
