namespace Attendance.Core
{
    public enum RejectLeaveApplicationError
    {
        // 依照 RejectAsync 的檢查順序排列
        LeaveApplicationNotFound,
        InvalidStatus, // 只有待審核的申請可以退回
        SelfReviewNotAllowed, // 審核人不能是申請人自己
        ReviewerNotFound,
        ReviewerNotEmployed, // 審核人今天不在職
        ConcurrencyConflict, // 使用者開啟後申請已被修改；檢查的時機見 ApproveLeaveApplicationError

        // 沒有 EmployeeNotFound / EmployeeNotEmployedOnDateRange：
        // 退回不會讓申請產生效力，申請人離職或資料找不到時，反而更需要能退回，
        // 否則申請會永遠停在待審核。
    }
}
