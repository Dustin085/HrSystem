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
        // 使用者開啟後申請已被修改（例如另一位主管同時審核）。
        // 例外：不照順序，實際上在 LeaveApplicationNotFound 之後就檢查版本，儲存時也會再檢查一次。
        ConcurrencyConflict,
    }
}
