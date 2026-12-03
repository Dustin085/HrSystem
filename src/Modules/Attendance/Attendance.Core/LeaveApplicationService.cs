using Attendance.Contracts;
using Organization.Contracts;

namespace Attendance.Core
{
    public sealed class LeaveApplicationService
    {
        private readonly LeaveApplicationRepository _repository;
        // 跨模組只透過 Organization.Contracts 的介面查詢員工
        private readonly IEmployeeDirectory _employeeDirectory;
        private readonly TimeProvider _timeProvider;

        public LeaveApplicationService(LeaveApplicationRepository repository,
            IEmployeeDirectory employeeDirectory,
            TimeProvider timeProvider)
        {
            _repository = repository;
            _employeeDirectory = employeeDirectory;
            _timeProvider = timeProvider;
        }

        /// <summary>
        /// 建立草稿。重疊檢查不在這裡做：規則只禁止和「待審核、已核准」的申請重疊，所以在送出時檢查。
        /// </summary>
        public async Task<Result<LeaveApplicationDto, CreateLeaveApplicationError>> CreateAsync(CreateLeaveApplicationRequest request)
        {
            // [Required] 已經驗證過以下屬性的存在
            var employeeId = request.EmployeeId!.Value;
            var type = request.Type!.Value;
            var start = request.Start!.Value;
            var end = request.End!.Value;
            var reason = request.Reason;

            if (!Enum.IsDefined(type))
            {
                return CreateLeaveApplicationError.UnknownLeaveType;
            }
            if (!DateRange.TryCreate(start, end, out DateRange dateRange))
            {
                return CreateLeaveApplicationError.InvalidDateRange;
            }
            if (type is LeaveApplicationType.PersonalLeave
                && string.IsNullOrWhiteSpace(reason))
            {
                return CreateLeaveApplicationError.PersonalLeaveWithoutReason;
            }
            if (type is LeaveApplicationType.PersonalLeave
                && dateRange.Duration > LeaveApplicationConstraints.MaxPersonalLeaveDays)
            {
                return CreateLeaveApplicationError.ExceedMaxPersonalLeaveDays;
            }

            var isEmployed = await _employeeDirectory.IsEmployedThroughoutAsync(employeeId, dateRange.Start, dateRange.End);
            switch (isEmployed)
            {
                case null:
                    return CreateLeaveApplicationError.EmployeeNotFound;
                case false:
                    return CreateLeaveApplicationError.EmployeeNotEmployedOnDateRange;
            }

            var leave = new LeaveApplication(employeeId, type, dateRange, reason);
            await _repository.AddAsync(leave);

            return leave.ToDto(_repository.GetVersion(leave));
        }

        /// <summary>
        /// 修改請假申請的內容（假別、期間、理由），只有草稿或已退回可以修改，狀態不變。
        /// 輸入的驗證規則和 CreateAsync 相同；重疊同樣不在這裡檢查，送出時才檢查。
        /// 修改已退回的申請時保留審核人與退回原因，讓申請人修改時還看得到退回的理由；重新送出時才清除。
        /// TODO: 加入登入功能後，只有申請人本人可以修改。
        /// </summary>
        public async Task<Result<LeaveApplicationDto, UpdateLeaveApplicationError>> UpdateAsync(Guid leaveId, UpdateLeaveApplicationRequest request)
        {
            // [Required] 已經驗證過以下屬性的存在
            var type = request.Type!.Value;
            var start = request.Start!.Value;
            var end = request.End!.Value;
            var reason = request.Reason;
            var version = request.Version;

            var leave = await _repository.FindAsync(leaveId);
            if (leave is null)
            {
                return UpdateLeaveApplicationError.LeaveApplicationNotFound;
            }
            if (!_repository.IsCurrentVersion(leave, version))
            {
                return UpdateLeaveApplicationError.ConcurrencyConflict;
            }
            if (!leave.CanEdit)
            {
                return UpdateLeaveApplicationError.InvalidStatus;
            }

            if (!Enum.IsDefined(type))
            {
                return UpdateLeaveApplicationError.UnknownLeaveType;
            }
            if (!DateRange.TryCreate(start, end, out DateRange dateRange))
            {
                return UpdateLeaveApplicationError.InvalidDateRange;
            }
            if (type is LeaveApplicationType.PersonalLeave && string.IsNullOrWhiteSpace(reason))
            {
                return UpdateLeaveApplicationError.PersonalLeaveWithoutReason;
            }
            if (type is LeaveApplicationType.PersonalLeave
                && dateRange.Duration > LeaveApplicationConstraints.MaxPersonalLeaveDays)
            {
                return UpdateLeaveApplicationError.ExceedMaxPersonalLeaveDays;
            }

            // 期間可能改變，原本通過的在職檢查不再成立，所以重新檢查
            var isEmployed = await _employeeDirectory.IsEmployedThroughoutAsync(
                leave.EmployeeId,
                dateRange.Start,
                dateRange.End);
            if (isEmployed is null)
            {
                return UpdateLeaveApplicationError.EmployeeNotFound;
            }
            if (isEmployed is false)
            {
                return UpdateLeaveApplicationError.EmployeeNotEmployedOnDateRange;
            }

            leave.Update(type, dateRange, reason);
            if (!await _repository.TrySaveChangesAsync())
            {
                return UpdateLeaveApplicationError.ConcurrencyConflict;
            }
            return leave.ToDto(_repository.GetVersion(leave));
        }

        public async Task<LeaveApplicationDto?> GetByIdAsync(Guid id)
        {
            var leave = await _repository.FindAsync(id);
            return leave?.ToDto(_repository.GetVersion(leave));
        }

        /// <summary>
        /// 送出申請（草稿或已退回 → 待審核）。在職和重疊都在這裡檢查，因為草稿階段日期可能被修改過。
        /// TODO: 加入登入功能後，只有申請人本人可以送出。
        /// </summary>
        public async Task<Result<LeaveApplicationDto, SubmitLeaveApplicationError>> SubmitAsync(Guid leaveId)
        {
            var leave = await _repository.FindAsync(leaveId);
            if (leave is null)
            {
                return SubmitLeaveApplicationError.LeaveApplicationNotFound;
            }
            // 先檢查狀態：不能送出時，就不需要跨模組查詢員工
            if (!leave.CanSubmit)
            {
                return SubmitLeaveApplicationError.InvalidStatus;
            }
            var isEmployed = await _employeeDirectory.IsEmployedThroughoutAsync(leave.EmployeeId, leave.DateRange.Start, leave.DateRange.End);
            switch (isEmployed)
            {
                case null:
                    return SubmitLeaveApplicationError.EmployeeNotFound;
                case false:
                    return SubmitLeaveApplicationError.EmployeeNotEmployedOnDateRange;
            }

            return await _repository.TrySubmitWithoutOverlapAsync(leave) switch
            {
                TrySubmitOutcome.Submitted => leave.ToDto(_repository.GetVersion(leave)),
                TrySubmitOutcome.InvalidStatus => SubmitLeaveApplicationError.InvalidStatus,
                TrySubmitOutcome.Overlapping => SubmitLeaveApplicationError.Overlapping,
                var outcome => throw new InvalidOperationException($"未處理的送出結果：{outcome}"),
            };
        }

        /// <summary>
        /// 核准申請（待審核 → 已核准）。
        /// TODO: reviewerId 之後從登入資訊取得，例如 ICurrentUser
        /// </summary>
        /// <param name="version">客戶端查詢時拿到的版本，確認核准的是使用者看到的內容。</param>
        public async Task<Result<LeaveApplicationDto, ApproveLeaveApplicationError>> ApproveAsync(
            Guid leaveId,
            Guid reviewerId,
            byte[] version)
        {
            var leave = await _repository.FindAsync(leaveId);
            if (leave is null)
            {
                return ApproveLeaveApplicationError.LeaveApplicationNotFound;
            }
            // 版本不同代表使用者開啟後申請已被修改，後面的檢查都是針對使用者沒看過的內容，所以最先檢查，
            // 也省下後面跨模組的查詢。
            // 這裡通過後，EF 記錄的 OriginalValue 就等於客戶端的版本，儲存時的 WHERE 會用它比對，
            // 不需要另外設定；比對之後、儲存之前被修改的情況，由 TrySaveChangesAsync 擋下。
            if (!_repository.IsCurrentVersion(leave, version))
            {
                return ApproveLeaveApplicationError.ConcurrencyConflict;
            }
            if (!leave.CanApprove)
            {
                return ApproveLeaveApplicationError.InvalidStatus;
            }
            if (leave.EmployeeId == reviewerId)
            {
                return ApproveLeaveApplicationError.SelfReviewNotAllowed;
            }
            // 用伺服器時區取「今天」，不能用 GetUtcNow()：台灣是 UTC+8，00:00–08:00 之間 UTC 的日期還是前一天。
            // 整個操作只讀一次時鐘：「今天」和審核時間來自同一個時間點，午夜前後才不會落在不同天。
            var now = _timeProvider.GetLocalNow();
            var today = DateOnly.FromDateTime(now.DateTime);
            var reviewerEmploymentStatus = await _employeeDirectory.GetEmploymentStatusOnAsync(reviewerId, today);
            if (reviewerEmploymentStatus is null)
            {
                return ApproveLeaveApplicationError.ReviewerNotFound;
            }
            if (reviewerEmploymentStatus is not EmploymentStatus.Active)
            {
                return ApproveLeaveApplicationError.ReviewerNotEmployed;
            }

            // 送出之後員工可能已經離職，核准前再確認一次
            var isEmployedThroughout = await _employeeDirectory.IsEmployedThroughoutAsync(
                leave.EmployeeId,
                leave.DateRange.Start,
                leave.DateRange.End);
            if (isEmployedThroughout is null)
            {
                return ApproveLeaveApplicationError.EmployeeNotFound;
            }
            if (isEmployedThroughout is false)
            {
                return ApproveLeaveApplicationError.EmployeeNotEmployedOnDateRange;
            }

            leave.Approve(reviewerId, now);
            // 從讀取到儲存之間，申請可能已被其他請求修改（例如另一位主管同時審核），
            // 這時 RowVersion 不同，不會寫入，避免後面的人覆蓋前面的結果
            if (!await _repository.TrySaveChangesAsync())
            {
                return ApproveLeaveApplicationError.ConcurrencyConflict;
            }
            return leave.ToDto(_repository.GetVersion(leave));
        }

        /// <summary>
        /// 退回申請（待審核 → 已退回）。
        /// 不檢查申請人：退回不會讓申請產生效力，申請人離職或找不到時更需要能退回。
        /// TODO: reviewerId 之後從登入資訊取得，例如 ICurrentUser
        /// </summary>
        /// <param name="version">客戶端查詢時拿到的版本，說明見 ApproveAsync。</param>
        public async Task<Result<LeaveApplicationDto, RejectLeaveApplicationError>> RejectAsync(
            Guid leaveId,
            Guid reviewerId,
            string rejectReason,
            byte[] version)
        {
            var leave = await _repository.FindAsync(leaveId);
            if (leave is null)
            {
                return RejectLeaveApplicationError.LeaveApplicationNotFound;
            }
            // 版本比對的說明見 ApproveAsync
            if (!_repository.IsCurrentVersion(leave, version))
            {
                return RejectLeaveApplicationError.ConcurrencyConflict;
            }
            if (!leave.CanReject)
            {
                return RejectLeaveApplicationError.InvalidStatus;
            }
            if (leave.EmployeeId == reviewerId)
            {
                return RejectLeaveApplicationError.SelfReviewNotAllowed;
            }

            // 用 GetLocalNow() 且只讀一次時鐘，原因同 ApproveAsync
            var now = _timeProvider.GetLocalNow();
            var today = DateOnly.FromDateTime(now.DateTime);
            var reviewerEmploymentStatus = await _employeeDirectory.GetEmploymentStatusOnAsync(reviewerId, today);
            if (reviewerEmploymentStatus is null)
            {
                return RejectLeaveApplicationError.ReviewerNotFound;
            }
            if (reviewerEmploymentStatus is not EmploymentStatus.Active)
            {
                return RejectLeaveApplicationError.ReviewerNotEmployed;
            }

            leave.Reject(reviewerId, rejectReason, now);
            // 並行衝突的說明見 ApproveAsync
            if (!await _repository.TrySaveChangesAsync())
            {
                return RejectLeaveApplicationError.ConcurrencyConflict;
            }
            return leave.ToDto(_repository.GetVersion(leave));
        }

        /// <summary>
        /// 撤回申請（草稿、待審核或已退回 → 已撤回）。撤回後不能再送出。
        /// 不檢查申請人是否存在或在職：撤回不會讓申請產生效力，申請人離職時更需要能撤回。
        /// TODO: 加入登入功能後，只有申請人本人可以撤回。
        /// </summary>
        /// <param name="version">客戶端查詢時拿到的版本，說明見 ApproveAsync。</param>
        public async Task<Result<LeaveApplicationDto, WithdrawLeaveApplicationError>> WithdrawAsync(
            Guid leaveId,
            byte[] version)
        {
            var leave = await _repository.FindAsync(leaveId);
            if (leave is null)
            {
                return WithdrawLeaveApplicationError.LeaveApplicationNotFound;
            }
            // 版本比對的說明見 ApproveAsync
            if (!_repository.IsCurrentVersion(leave, version))
            {
                return WithdrawLeaveApplicationError.ConcurrencyConflict;
            }
            if (!leave.CanWithdraw)
            {
                return WithdrawLeaveApplicationError.InvalidStatus;
            }

            leave.Withdraw();
            // 並行衝突的說明見 ApproveAsync
            if (!await _repository.TrySaveChangesAsync())
            {
                return WithdrawLeaveApplicationError.ConcurrencyConflict;
            }
            return leave.ToDto(_repository.GetVersion(leave));
        }
    }
}
