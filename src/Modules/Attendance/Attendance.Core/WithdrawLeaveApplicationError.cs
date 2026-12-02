namespace Attendance.Core
{
    public enum WithdrawLeaveApplicationError
    {
        // 依照 WithdrawAsync 的檢查順序排列
        LeaveApplicationNotFound,
        InvalidStatus, // 只有草稿、待審核或已退回的申請可以撤回
        ConcurrencyConflict, // 儲存時發現申請已被其他請求修改（例如主管同時審核）
    }
}
