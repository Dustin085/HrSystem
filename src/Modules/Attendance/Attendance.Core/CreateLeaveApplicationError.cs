namespace Attendance.Core
{
    public enum CreateLeaveApplicationError
    {
        // 依照 CreateAsync 的檢查順序排列
        UnknownLeaveType,
        InvalidDateRange, // 結束日早於開始日
        PersonalLeaveWithoutReason,
        ExceedMaxPersonalLeaveDays,
        EmployeeNotFound,
        EmployeeNotEmployedOnDateRange, // 請假的某一日員工不在職
        // 沒有 Overlapping：建立草稿時不檢查重疊，送出時才檢查（見 SubmitLeaveApplicationError）
    }
}
