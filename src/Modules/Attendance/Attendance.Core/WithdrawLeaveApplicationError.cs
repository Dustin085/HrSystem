namespace Attendance.Core
{
    public enum WithdrawLeaveApplicationError
    {
        // 依照 WithdrawAsync 的檢查順序排列
        LeaveApplicationNotFound,
        InvalidStatus, // 只有草稿、待審核或已退回的申請可以撤回
        ConcurrencyConflict, // 使用者開啟後申請已被修改；檢查的時機見 ApproveLeaveApplicationError
    }
}
