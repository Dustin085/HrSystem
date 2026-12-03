using Attendance.Contracts;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Attendance.Core
{
    [ApiController]
    [Route("api/leave-applications")]
    public sealed class LeaveApplicationsController : ControllerBase
    {
        private readonly LeaveApplicationService _leaveApplicationService;

        public LeaveApplicationsController(LeaveApplicationService leaveApplicationService)
        {
            _leaveApplicationService = leaveApplicationService;
        }

        /// <summary>建立請假申請的草稿。</summary>
        [HttpPost]
        [ProducesResponseType<LeaveApplicationDto>(StatusCodes.Status201Created)]
        [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
        public async Task<ActionResult<LeaveApplicationDto>> CreateLeaveApplication(CreateLeaveApplicationRequest request)
        {
            var result = await _leaveApplicationService.CreateAsync(request);

            if (result.IsSuccess)
            {
                return CreatedAtAction(nameof(GetLeaveApplication), new { id = result.Value.Id }, result.Value);
            }

            // 建立時使用者可以修改表單，所以錯誤都放在需要修改的欄位上
            return result.Error.Value switch
            {
                CreateLeaveApplicationError.UnknownLeaveType =>
                    FieldError(nameof(request.Type), "無效的假別。"),

                CreateLeaveApplicationError.InvalidDateRange =>
                    FieldError(nameof(request.End), "結束日不能早於開始日。"),

                CreateLeaveApplicationError.PersonalLeaveWithoutReason =>
                    FieldError(nameof(request.Reason), "事假必須填寫請假理由。"),

                CreateLeaveApplicationError.ExceedMaxPersonalLeaveDays =>
                    FieldError(nameof(request.End), $"事假最多 {LeaveApplicationConstraints.MaxPersonalLeaveDays} 天。"),

                CreateLeaveApplicationError.EmployeeNotFound =>
                    FieldError(nameof(request.EmployeeId), "找不到此員工。"),

                CreateLeaveApplicationError.EmployeeNotEmployedOnDateRange =>
                    FieldError(nameof(request.End), "請假期間內有此員工不在職的日子（尚未到職或已離職）。"),

                _ => throw new InvalidOperationException($"未處理的錯誤：{result.Error}"),
            };
        }

        [HttpGet("{id:guid}")]
        [ProducesResponseType<LeaveApplicationDto>(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<LeaveApplicationDto>> GetLeaveApplication([FromRoute] Guid id)
        {
            var leave = await _leaveApplicationService.GetByIdAsync(id);
            return leave is null ? NotFound() : leave;
        }

        /// <summary>
        /// 修改請假申請（只有草稿或已退回可以修改）。PUT 是整筆取代，所有欄位都要送。
        /// TODO: 加入登入功能後，只有申請人本人可以修改。
        /// </summary>
        [HttpPut("{id:guid}")]
        [ProducesResponseType<LeaveApplicationDto>(StatusCodes.Status200OK)]
        [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
        public async Task<ActionResult<LeaveApplicationDto>> UpdateLeaveApplication(
            [FromRoute] Guid id,
            [FromBody] UpdateLeaveApplicationRequest request)
        {
            var result = await _leaveApplicationService.UpdateAsync(id, request);

            if (result.IsSuccess)
            {
                return Ok(result.Value);
            }

            // 400／409 的判斷原則同 ApproveLeaveApplication；欄位錯誤的訊息和 CreateLeaveApplication 相同
            return result.Error.Value switch
            {
                UpdateLeaveApplicationError.LeaveApplicationNotFound => NotFound(),

                UpdateLeaveApplicationError.ConcurrencyConflict => ConcurrencyConflict(),

                UpdateLeaveApplicationError.InvalidStatus =>
                    Problem(
                        statusCode: StatusCodes.Status409Conflict,
                        title: "請假申請無法修改",
                        detail: "只有草稿或已退回的請假申請可以修改。"),

                UpdateLeaveApplicationError.UnknownLeaveType =>
                    FieldError(nameof(request.Type), "無效的假別。"),

                UpdateLeaveApplicationError.InvalidDateRange =>
                    FieldError(nameof(request.End), "結束日不能早於開始日。"),

                UpdateLeaveApplicationError.PersonalLeaveWithoutReason =>
                    FieldError(nameof(request.Reason), "事假必須填寫請假理由。"),

                UpdateLeaveApplicationError.ExceedMaxPersonalLeaveDays =>
                    FieldError(nameof(request.End), $"事假最多 {LeaveApplicationConstraints.MaxPersonalLeaveDays} 天。"),

                // 不用 404 的原因同 SubmitLeaveApplication；也不是欄位錯誤，因為員工不是這次輸入的值
                UpdateLeaveApplicationError.EmployeeNotFound =>
                    Problem(
                        statusCode: StatusCodes.Status409Conflict,
                        title: "找不到申請人",
                        detail: "找不到此請假申請的申請人。"),

                // 改日期就可能成功，所以是欄位錯誤（和 Create 相同）
                UpdateLeaveApplicationError.EmployeeNotEmployedOnDateRange =>
                    FieldError(nameof(request.End), "請假期間內有此員工不在職的日子（尚未到職或已離職）。"),

                _ => throw new InvalidOperationException($"未處理的錯誤：{result.Error}"),
            };
        }

        /// <summary>送出請假申請（草稿或已退回 → 待審核）。</summary>
        [HttpPost("{id:guid}/submit")]
        [ProducesResponseType<LeaveApplicationDto>(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
        public async Task<ActionResult<LeaveApplicationDto>> SubmitLeaveApplication([FromRoute] Guid id)
        {
            var result = await _leaveApplicationService.SubmitAsync(id);

            if (result.IsSuccess)
            {
                return Ok(result.Value);
            }

            // 送出沒有表單欄位，所以用 Problem() 說明原因
            return result.Error.Value switch
            {
                // 和 GetLeaveApplication 一致：404 不帶內容
                SubmitLeaveApplicationError.LeaveApplicationNotFound => NotFound(),

                SubmitLeaveApplicationError.InvalidStatus =>
                    Problem(
                        statusCode: StatusCodes.Status409Conflict,
                        title: "請假申請無法送出",
                        detail: "只有草稿或已退回的請假申請可以送出。"),

                SubmitLeaveApplicationError.Overlapping =>
                    Problem(
                        statusCode: StatusCodes.Status409Conflict,
                        title: "請假期間重疊",
                        detail: "此員工在這段期間已有待審核或已核准的請假申請。"),

                SubmitLeaveApplicationError.EmployeeNotEmployedOnDateRange =>
                    Problem(
                        statusCode: StatusCodes.Status409Conflict,
                        title: "員工不在職",
                        detail: "請假期間內有此員工不在職的日子（尚未到職或已離職）。"),

                // 不用 404：網址指的是請假申請，而申請本身存在，只是對應的員工找不到（資料不一致）
                SubmitLeaveApplicationError.EmployeeNotFound =>
                    Problem(
                        statusCode: StatusCodes.Status409Conflict,
                        title: "找不到申請人",
                        detail: "找不到此請假申請的申請人。"),

                _ => throw new InvalidOperationException($"未處理的錯誤：{result.Error}"),
            };
        }

        /// <summary>
        /// 核准請假申請（待審核 → 已核准）。
        /// TODO: 加入登入功能後，審核人改從登入資訊取得，不再由 request 傳入。
        /// </summary>
        [HttpPost("{id:guid}/approve")]
        [ProducesResponseType<LeaveApplicationDto>(StatusCodes.Status200OK)]
        [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
        public async Task<ActionResult<LeaveApplicationDto>> ApproveLeaveApplication([FromRoute] Guid id,
            [FromBody] ApproveLeaveApplicationRequest request)
        {
            // [Required] 已經保證 ReviewerId 不是 null。
            // 但編譯器不知道，對 Nullable<Guid> 取 .Value 會出現 CS8629，所以用 ! 告訴它不會是 null。
            var result = await _leaveApplicationService.ApproveAsync(id, request.ReviewerId!.Value, request.Version);

            if (result.IsSuccess)
            {
                return Ok(result.Value);
            }

            // 原則：換一個輸入值就能成功的是 400（欄位錯誤）；申請本身的狀態不允許的是 409。
            return result.Error.Value switch
            {
                ApproveLeaveApplicationError.LeaveApplicationNotFound => NotFound(),

                ApproveLeaveApplicationError.InvalidStatus =>
                    Problem(
                        statusCode: StatusCodes.Status409Conflict,
                        title: "請假申請無法核准",
                        detail: "只有待審核的請假申請可以核准。"),

                // 以下三個錯誤都是 ReviewerId 這個欄位造成的，換一位審核人就能成功，所以用欄位錯誤。
                // TODO: 審核人改從登入資訊取得後，就不是使用者輸入的欄位了：
                //       SelfReviewNotAllowed 應改為 403，ReviewerNotFound／ReviewerNotEmployed 應改為 401 或 403。
                ApproveLeaveApplicationError.SelfReviewNotAllowed =>
                    FieldError(nameof(request.ReviewerId), "不能審核自己的請假申請。"),

                ApproveLeaveApplicationError.ReviewerNotFound =>
                    FieldError(nameof(request.ReviewerId), "找不到此審核人。"),

                ApproveLeaveApplicationError.ReviewerNotEmployed =>
                    FieldError(nameof(request.ReviewerId), "審核人今天不是在職狀態。"),

                // 不用 404：網址指的是請假申請，而申請本身存在，只是對應的員工找不到（資料不一致）
                ApproveLeaveApplicationError.EmployeeNotFound =>
                    Problem(
                        statusCode: StatusCodes.Status409Conflict,
                        title: "找不到申請人",
                        detail: "找不到此請假申請的申請人。"),

                ApproveLeaveApplicationError.EmployeeNotEmployedOnDateRange =>
                    Problem(
                        statusCode: StatusCodes.Status409Conflict,
                        title: "申請人不在職",
                        detail: "申請人在送出後到職日或離職日有異動，請假期間內有不在職的日子。"),

                ApproveLeaveApplicationError.ConcurrencyConflict => ConcurrencyConflict(),

                _ => throw new InvalidOperationException($"未處理的錯誤：{result.Error}"),
            };
        }

        /// <summary>
        /// 退回請假申請（待審核 → 已退回）。退回後申請人可以修改並重新送出。
        /// TODO: 加入登入功能後，審核人改從登入資訊取得，不再由 request 傳入。
        /// </summary>
        [HttpPost("{id:guid}/reject")]
        [ProducesResponseType<LeaveApplicationDto>(StatusCodes.Status200OK)]
        [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
        public async Task<ActionResult<LeaveApplicationDto>> RejectLeaveApplication([FromRoute] Guid id,
            [FromBody] RejectLeaveApplicationRequest request)
        {
            // ! 的原因同 ApproveLeaveApplication
            var result = await _leaveApplicationService.RejectAsync(id, request.ReviewerId!.Value, request.RejectReason, request.Version);

            if (result.IsSuccess)
            {
                return Ok(result.Value);
            }

            // 400／409 的判斷原則同 ApproveLeaveApplication
            return result.Error.Value switch
            {
                RejectLeaveApplicationError.LeaveApplicationNotFound => NotFound(),

                RejectLeaveApplicationError.InvalidStatus =>
                    Problem(
                        statusCode: StatusCodes.Status409Conflict,
                        title: "請假申請無法退回",
                        detail: "只有待審核的請假申請可以退回。"),

                // TODO: 審核人改從登入資訊取得後，改為 403／401，同 ApproveLeaveApplication
                RejectLeaveApplicationError.SelfReviewNotAllowed =>
                    FieldError(nameof(request.ReviewerId), "不能審核自己的請假申請。"),

                RejectLeaveApplicationError.ReviewerNotFound =>
                    FieldError(nameof(request.ReviewerId), "找不到此審核人。"),

                RejectLeaveApplicationError.ReviewerNotEmployed =>
                    FieldError(nameof(request.ReviewerId), "審核人今天不是在職狀態。"),

                RejectLeaveApplicationError.ConcurrencyConflict => ConcurrencyConflict(),

                _ => throw new InvalidOperationException($"未處理的錯誤：{result.Error}"),
            };
        }

        /// <summary>
        /// 撤回請假申請（草稿、待審核或已退回 → 已撤回）。
        /// TODO: 加入登入功能後，只有申請人本人可以撤回。
        /// </summary>
        [HttpPost("{id:guid}/withdraw")]
        [ProducesResponseType<LeaveApplicationDto>(StatusCodes.Status200OK)]
        [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
        public async Task<ActionResult<LeaveApplicationDto>> WithdrawLeaveApplication([FromRoute] Guid id,
            [FromBody] WithdrawLeaveApplicationRequest request)
        {
            var result = await _leaveApplicationService.WithdrawAsync(id, request.Version);
            if (result.IsSuccess)
            {
                return Ok(result.Value);
            }

            return result.Error.Value switch
            {
                WithdrawLeaveApplicationError.LeaveApplicationNotFound => NotFound(),
                WithdrawLeaveApplicationError.InvalidStatus =>
                    Problem(
                        statusCode: StatusCodes.Status409Conflict,
                        title: "請假申請無法撤回",
                        detail: "只有草稿、待審核或已退回的請假申請可以撤回。"),
                WithdrawLeaveApplicationError.ConcurrencyConflict => ConcurrencyConflict(),
                _ => throw new InvalidOperationException($"未處理的錯誤：{result.Error}"),
            };
        }

        /// <summary>
        /// 使用者開啟後申請已被修改：送來的版本不是最新的，或處理期間被其他請求修改。
        /// 兩種情況對使用者都是「請重新整理」，所以共用同一個回應。
        /// 用 409：版本放在 body，不是 HTTP 的 precondition（If-Match），所以不用 412。
        /// </summary>
        private ObjectResult ConcurrencyConflict()
        {
            return Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "請假申請已被其他人處理",
                detail: "這張請假申請在你開啟後已被修改，請重新整理後再試一次。");
        }

        /// <summary>回傳和 [Required] 驗證失敗相同格式的 400，前端可以用同一套方式顯示欄位錯誤。</summary>
        private ActionResult FieldError(string field, string message)
        {
            ModelState.AddModelError(field, message);
            return ValidationProblem(ModelState);
        }
    }
}
