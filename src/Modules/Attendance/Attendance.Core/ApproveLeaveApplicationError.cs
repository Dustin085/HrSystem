namespace Attendance.Core
{
    public enum ApproveLeaveApplicationError
    {
        // 依照 ApproveAsync 的檢查順序排列
        LeaveApplicationNotFound,
        InvalidStatus, // 只有待審核的申請可以核准
        SelfReviewNotAllowed, // 審核人不能是申請人自己
        ReviewerNotFound,
        ReviewerNotEmployed, // 審核人今天不在職
        EmployeeNotFound,
        EmployeeNotEmployedOnDateRange, // 送出後申請人離職，請假的某一日已不在職
        ConcurrencyConflict, // 儲存時發現申請已被其他請求修改（例如另一位主管同時審核）
    }
}
