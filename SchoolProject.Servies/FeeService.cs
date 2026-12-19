using Microsoft.EntityFrameworkCore;
using SchoolProject.Models;
using SchoolProject.Repositories;
using SchoolProject.ViewModels;

namespace SchoolProject.Servies
{
    public sealed class FeeOperationException(string message) : Exception(message) { }

    public class FeeService: IFeeService
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly IAuditService _audit;


        public FeeService(
            IUnitOfWork unitOfWork,
            IAuditService audit)
        {
            _unitOfWork = unitOfWork;
            _audit = audit;
        }

        // ============================================================
        // GET ALL FEES
        // ============================================================

        public async Task<List<FeeViewModel>> GetAllFees()
        {
            var repository =
                _unitOfWork.GenericRepository<Fee>();

            var fees = repository
                .GetAll(include: q => q.Include(f => f.Student).Include(f => f.Subject).Include(f => f.Session))
                .ToList();

            var official = await _unitOfWork.GenericRepository<Enroll>().Query()
                .Where(e => e.ClassSessionId != null && e.ClassSession != null &&
                    (e.Status == EnrollStatus.Approved || e.Status == EnrollStatus.Completed || e.Status == EnrollStatus.Failed) &&
                    (e.ClassSession.Status == ClassSessionStatus.Confirmed || e.ClassSession.Status == ClassSessionStatus.InProgress ||
                     e.ClassSession.Status == ClassSessionStatus.Completed))
                .Select(e => new { e.StudentId, e.SubjectId, e.SessionId }).ToListAsync();
            var eligible = official.Select(e => (e.StudentId, e.SubjectId, e.SessionId)).ToHashSet();
            return fees.Select(f => new FeeViewModel(f) {
                SettlementReference = f.SettlementReference,
                CanConfirmSettlement = SchoolProject.Utilities.TuitionPolicy.CanReconcile(f) &&
                    eligible.Contains((f.StudentId, f.SubjectId, f.SessionId))
            }).ToList();
        }


        // ============================================================
        // GET FEE BY ID
        // ============================================================

        public async Task<FeeViewModel?> GetFeeById(int id)
        {
            var repository =
                _unitOfWork.GenericRepository<Fee>();

            var fee = await repository
                .GetByIdAsync(x => x.Id == id, include: q => q.Include(f => f.Student).Include(f => f.Subject).Include(f => f.Session));

            if (fee == null)
            {
                return null;
            }

            return new FeeViewModel(fee) {
                SettlementReference = fee.SettlementReference,
                CanConfirmSettlement = SchoolProject.Utilities.TuitionPolicy.CanReconcile(fee) &&
                    await _unitOfWork.GenericRepository<Enroll>().Query().AnyAsync(e =>
                        e.StudentId == fee.StudentId && e.SubjectId == fee.SubjectId && e.SessionId == fee.SessionId &&
                        e.ClassSession != null &&
                        (e.Status == EnrollStatus.Approved || e.Status == EnrollStatus.Completed || e.Status == EnrollStatus.Failed) &&
                        (e.ClassSession.Status == ClassSessionStatus.Confirmed || e.ClassSession.Status == ClassSessionStatus.InProgress ||
                         e.ClassSession.Status == ClassSessionStatus.Completed))
            };
        }


        // ============================================================
        // CREATE FEE
        // ============================================================

        public async Task<FeeViewModel> CreateFee(
            CreateFeeViewModel vm)
        {
            // --------------------------------------------------------
            // 1. Kiểm tra Student
            // --------------------------------------------------------

            var studentRepository =
                _unitOfWork.GenericRepository<Student>();

            var student = await studentRepository
                .GetByIdAsync(x => x.Id == vm.StudentId);

            if (student == null || student.IsDeleted)
            {
                throw new FeeOperationException(
                    "Không tìm thấy sinh viên.");
            }


            // --------------------------------------------------------
            // 2. Kiểm tra Subject
            // --------------------------------------------------------

            var subjectRepository =
                _unitOfWork.GenericRepository<Subject>();

            var subject = await subjectRepository
                .GetByIdAsync(x => x.Id == vm.SubjectId);

            if (subject == null)
            {
                throw new FeeOperationException(
                    "Không tìm thấy môn học.");
            }


            // --------------------------------------------------------
            // 3. Kiểm tra Session
            // --------------------------------------------------------

            var sessionRepository =
                _unitOfWork.GenericRepository<Session>();

            var session = await sessionRepository
                .GetByIdAsync(x => x.Id == vm.SessionId);

            if (session == null)
            {
                throw new FeeOperationException(
                    "Không tìm thấy session.");
            }


            // --------------------------------------------------------
            // 4. Kiểm tra Student đã đăng ký Subject chưa
            //
            // Student
            //     ↓
            //   Enroll
            //     ↓
            //    Fee
            // --------------------------------------------------------

            var enrollRepository =
                _unitOfWork.GenericRepository<Enroll>();

            var enroll = enrollRepository
                .GetAll(filter: x =>
                    x.StudentId == vm.StudentId &&
                    x.SubjectId == vm.SubjectId &&
                    x.SessionId == vm.SessionId && x.Status == EnrollStatus.Registered)
                .FirstOrDefault();

            if (enroll == null)
            {
                throw new FeeOperationException(
                    "Sinh viên chưa đăng ký môn học này.");
            }


            // --------------------------------------------------------
            // 5. Kiểm tra TuitionRate
            // --------------------------------------------------------

            var tuitionRateRepository =
           _unitOfWork.GenericRepository<TuitionRate>();

            var tuitionRate = tuitionRateRepository
                .GetAll(filter: x =>
                    x.SessionId == vm.SessionId)
                .FirstOrDefault();

            if (tuitionRate == null)
            {
                throw new FeeOperationException(
                    "Không tìm thấy mức học phí của năm học.");
            }


            // --------------------------------------------------------
            // 6. Lấy số tín chỉ
            // --------------------------------------------------------

            int credits = subject.Credits;

            if (credits <= 0)
            {
                throw new FeeOperationException(
                    "Số tín chỉ của môn học không hợp lệ.");
            }


            // --------------------------------------------------------
            // 7. Lấy giá tiền / tín chỉ
            // --------------------------------------------------------

            decimal pricePerCredit =
                tuitionRate.PricePerCredit;


            // --------------------------------------------------------
            // 8. Tính tổng học phí
            // --------------------------------------------------------

            decimal amount =
                credits * pricePerCredit;


            // --------------------------------------------------------
            // 9. Kiểm tra Fee đã tồn tại chưa
            //
            // Student + Subject + Session
            // chỉ được có 1 Fee
            // --------------------------------------------------------

            var feeRepository =
                _unitOfWork.GenericRepository<Fee>();

            var exists = feeRepository
                .Exists(x =>
                    x.StudentId == vm.StudentId &&
                    x.SubjectId == vm.SubjectId &&
                    x.SessionId == vm.SessionId);

            if (exists)
            {
                throw new FeeOperationException(
                    "Sinh viên đã có học phí cho môn học này.");
            }


            // --------------------------------------------------------
            // 10. Tạo Fee
            // --------------------------------------------------------

            var classSession = enroll.ClassSessionId.HasValue
                ? await _unitOfWork.GenericRepository<ClassSession>()
                    .GetByIdAsync(x => x.Id == enroll.ClassSessionId.Value)
                : null;
            if (classSession == null ||
                classSession.Status is ClassSessionStatus.Cancelled or ClassSessionStatus.PaymentClosed
                    or ClassSessionStatus.Confirmed or ClassSessionStatus.InProgress or ClassSessionStatus.Completed)
                throw new FeeOperationException("Chỉ tạo bổ sung học phí cho đăng ký còn hiệu lực trước khi kết thúc thanh toán.");
            var fee = new Fee
            {
                StudentId = vm.StudentId,
                SubjectId = vm.SubjectId,
                SessionId = vm.SessionId,

                Credits = credits,
                PricePerCredit = pricePerCredit,

                // Học phí gốc
                Amount = amount,

                // Chưa thanh toán trễ nên chưa có tiền phạt
                LateFee = 0,

                // Tổng tiền ban đầu bằng học phí gốc
                TotalAmount = amount,

                PaymentStartDate = classSession.PaymentStartDate ?? DateTime.MinValue,
                DueDate = classSession.PaymentEndDate ?? vm.DueDate,

                Status = "Unpaid",
                FundsStatus = "NotReceived"
            };


            // --------------------------------------------------------
            // 11. Add
            // --------------------------------------------------------

            feeRepository.Add(fee);


            // --------------------------------------------------------
            // 12. Save
            // --------------------------------------------------------

            _unitOfWork.Save();


            // --------------------------------------------------------
            // 13. Lấy lại Fee
            // --------------------------------------------------------

            var result = await feeRepository
                .GetByIdAsync(x => x.Id == fee.Id);

            if (result == null)
            {
                throw new FeeOperationException(
                    "Không thể tạo học phí.");
            }


            return new FeeViewModel(result);
        }


        // ============================================================
        // UPDATE FEE
        // ============================================================

        public async Task<FeeViewModel> UpdateFee(int id, UpdateFeeViewModel vm)
        {
            await using var transaction = await _unitOfWork.BeginTransactionAsync();
            await _unitOfWork.LockFeeAsync(id);
            var fee = await _unitOfWork.GenericRepository<Fee>()
                .GetByIdAsync(f => f.Id == id, disabledTracking: false);
            if (fee == null) throw new KeyNotFoundException("Không tìm thấy học phí.");
            if (vm.Status != fee.Status)
                throw new FeeOperationException("Không đổi trạng thái học phí thủ công. Dùng xác nhận thu tiền hoặc quy trình hủy lớp/hoàn tiền.");
            if (fee.Status != "Unpaid" || fee.FundsStatus != "NotReceived" ||
                fee.PaymentStartDate != DateTime.MinValue ||
                !string.IsNullOrEmpty(fee.TransactionId))
                throw new FeeOperationException("Thời hạn đã được đồng bộ theo lớp hoặc học phí có giao dịch.");
            if (vm.DueDate <= DateTime.Now)
                throw new FeeOperationException("Hạn đóng phải ở tương lai.");
            var oldDue = fee.DueDate;
            fee.DueDate = vm.DueDate;
            _audit.Record($"Điều chỉnh hạn học phí {id}: {oldDue:O} -> {fee.DueDate:O}.");
            await _unitOfWork.SaveAsync();
            await transaction.CommitAsync();
            return new FeeViewModel(fee);
        }

        // Admin records an externally received cash payment, never an arbitrary status change.
        public async Task<FeeViewModel> ConfirmCash(int id, ConfirmCashFeeViewModel vm)
        {
            var reference = vm.Reference?.Trim() ?? "";
            if (reference.Length == 0 || reference.Length > 80 || reference.Any(char.IsControl) || vm.Amount <= 0)
                throw new FeeOperationException("Cần mã phiếu thu và số tiền hợp lệ.");
            var snapshot = await _unitOfWork.GenericRepository<Fee>()
                .GetByIdAsync(f => f.Id == id);
            if (snapshot == null) throw new KeyNotFoundException("Không tìm thấy học phí.");
            var classes = await _unitOfWork.GenericRepository<Enroll>().Query()
                .Where(e => e.StudentId == snapshot.StudentId && e.SubjectId == snapshot.SubjectId &&
                    e.SessionId == snapshot.SessionId && e.Status == EnrollStatus.Registered &&
                    e.ClassSessionId != null)
                .Select(e => e.ClassSessionId!.Value).Distinct().ToListAsync();
            if (classes.Count != 1)
                throw new FeeOperationException("Không tìm thấy một lớp đăng ký hợp lệ để thu tiền.");
            var classId = classes[0];

            await using var transaction = await _unitOfWork.BeginTransactionAsync();
            await _unitOfWork.LockClassSessionAsync(classId);
            await _unitOfWork.LockFeeAsync(id);
            var fee = await _unitOfWork.GenericRepository<Fee>()
                .GetByIdAsync(f => f.Id == id, disabledTracking: false);
            if (fee == null) throw new KeyNotFoundException("Không tìm thấy học phí.");
            var now = DateTime.Now;
            if (fee.Status != "Unpaid" && fee.Status != "Pending" && fee.Status != "Overdue" ||
                fee.FundsStatus != "NotReceived" || fee.PaidAt != null ||
                !string.IsNullOrEmpty(fee.TransactionId))
                throw new FeeOperationException("Khoản phí không còn đủ điều kiện ghi nhận thu tiền.");
            if (fee.TotalAmount <= 0 || vm.Amount != fee.TotalAmount)
                throw new FeeOperationException("Số tiền phải đúng bằng tổng học phí hiện tại.");
            var valid = await _unitOfWork.GenericRepository<Enroll>().Query()
                .AnyAsync(e => e.StudentId == fee.StudentId && e.SubjectId == fee.SubjectId &&
                    e.SessionId == fee.SessionId && e.Status == EnrollStatus.Registered &&
                    e.ClassSessionId == classId && e.ClassSession != null &&
                    e.ClassSession.Status == ClassSessionStatus.PaymentOpen &&
                    e.ClassSession.PaymentStartDate != null && e.ClassSession.PaymentEndDate != null &&
                    e.ClassSession.PaymentStartDate <= now && e.ClassSession.PaymentEndDate >= now);
            if (!valid)
                throw new FeeOperationException("Lớp không đang trong thời gian thu học phí.");
            var onlineWindow = now.AddMinutes(-15);
            if (await _unitOfWork.GenericRepository<SePayPayment>().Query().AnyAsync(p => p.FeeId == id &&
                    (p.Status == "Paid" || p.Status == "RefundPending" || (p.Status == "Pending" && p.CreatedAt >= onlineWindow))) ||
                await _unitOfWork.GenericRepository<VnPayPayment>().Query().AnyAsync(p => p.FeeId == id &&
                    (p.Status == "Paid" || p.Status == "RefundPending" || (p.Status == "Pending" && p.CreatedAt >= onlineWindow))))
                throw new FeeOperationException("Có giao dịch trực tuyến đang xử lý hoặc cần đối soát. Chưa thể ghi nhận tiền mặt.");
            fee.Status = "Paid";
            fee.PaymentMethod = "CASH";
            fee.TransactionId = reference;
            fee.PaidAt = now;
            fee.FundsStatus = "Held";
            _audit.Record($"Thu tiền mặt: fee={id}; amount={vm.Amount}; receipt={reference}");
            await _unitOfWork.SaveAsync();
            await transaction.CommitAsync();
            return new FeeViewModel(fee);
        }

        public async Task<SettlementReviewViewModel?> GetSettlementReview(int id)
        {
            // Same snapshot for fee eligibility, records and attachment metadata.
            await using var transaction = await _unitOfWork.BeginTransactionAsync();
            var feeView = await GetFeeById(id);
            if (feeView == null) return null;
            var fee = await _unitOfWork.GenericRepository<Fee>().GetByIdAsync(f => f.Id == id);
            if (fee == null) return null;
            var (sepay, vnpay) = await LoadSettlementPayments(id);
            var check = SchoolProject.Utilities.SettlementReviewPolicy.Review(fee, sepay, vnpay);
            var rows = sepay.Select(p => new SettlementTransactionViewModel(p.Id, "SEPAY", p.PaymentMethod,
                p.StudentId, p.OrderInvoiceNumber, p.SePayOrderId, p.TransactionId, p.Amount, p.Status, p.CreatedAt,
                p.PaidAt, p.RefundedAt, p.RefundTransactionNo))
                .Concat(vnpay.Select(p => new SettlementTransactionViewModel(p.Id, "VNPAY", p.BankCode,
                    p.StudentId, p.TxnRef, null, p.TransactionNo, p.Amount, p.Status, p.CreatedAt,
                    p.PaidAt, p.RefundedAt, p.RefundTransactionNo))).ToList();
            if (fee.PaymentMethod == "CASH" && fee.PaidAt.HasValue)
                rows.Add(new SettlementTransactionViewModel(fee.Id, "CASH", "CASH", fee.StudentId, null, null,
                    fee.TransactionId, fee.TotalAmount,
                    fee.FundsStatus is "RefundPending" or "Refunded" ? fee.FundsStatus : fee.Status,
                    fee.PaidAt.Value, fee.PaidAt, fee.RefundedAt, null));
            var file = await _unitOfWork.GenericRepository<FeeSettlementEvidence>().Query()
                .Where(e => e.FeeId == id)
                .Select(e => new SettlementEvidenceViewModel(e.FileName, e.ContentType, e.SizeBytes, e.CreatedAt))
                .SingleOrDefaultAsync();
            var block = !feeView.CanConfirmSettlement
                ? "Chỉ đối soát khoản đã thu hợp lệ của lớp đã xác nhận và chưa đối soát."
                : check.BlockReason;
            var result = new SettlementReviewViewModel
            {
                Fee = feeView, RecordedAmount = check.RecordedAmount,
                CanConfirm = feeView.CanConfirmSettlement && check.BlockReason == null && file == null,
                BlockReason = file != null ? "Khoản thu đã có chứng từ đối soát." : block,
                Transactions = rows.OrderByDescending(x => x.CreatedAt).ToList(), Evidence = file
            };
            await transaction.CommitAsync();
            return result;
        }

        public Task<FeeSettlementEvidence?> GetSettlementEvidence(int id) =>
            _unitOfWork.GenericRepository<FeeSettlementEvidence>().Query()
                .SingleOrDefaultAsync(e => e.FeeId == id);

        private async Task<(List<SePayPayment>, List<VnPayPayment>)> LoadSettlementPayments(int id)
        {
            var sp = await _unitOfWork.GenericRepository<SePayPayment>().Query().Where(p => p.FeeId == id).ToListAsync();
            var vp = await _unitOfWork.GenericRepository<VnPayPayment>().Query().Where(p => p.FeeId == id).ToListAsync();
            return (sp, vp);
        }

        // Admin records evidence of externally completed settlement; never sends money.
        public async Task<FeeViewModel> ConfirmSettlement(int id, ConfirmCashFeeViewModel vm, string fileName, byte[] attachment)
        {
            var reference = vm.Reference?.Trim() ?? "";
            if (reference.Length == 0 || reference.Length > 80 || reference.Any(char.IsControl))
                throw new FeeOperationException("Nhập mã chứng từ đối soát (tối đa 80 ký tự).");
            var checkedFile = SchoolProject.Utilities.SettlementEvidencePolicy.Check(fileName, attachment);
            if (checkedFile == null)
                throw new FeeOperationException("Chứng từ bắt buộc là PNG, JPG/JPEG hoặc PDF tối đa 2 MB, đúng định dạng tệp.");
            var snapshot = await _unitOfWork.GenericRepository<Fee>().GetByIdAsync(f => f.Id == id);
            if (snapshot == null) throw new KeyNotFoundException("Không tìm thấy học phí.");
            var classIds = await _unitOfWork.GenericRepository<Enroll>().Query()
                .Where(e => e.StudentId == snapshot.StudentId && e.SubjectId == snapshot.SubjectId &&
                    e.SessionId == snapshot.SessionId && e.ClassSessionId.HasValue &&
                    (e.Status == EnrollStatus.Approved || e.Status == EnrollStatus.Completed || e.Status == EnrollStatus.Failed))
                .Select(e => e.ClassSessionId!.Value).Distinct().ToListAsync();
            if (classIds.Count != 1)
                throw new FeeOperationException("Chỉ đối soát học phí của lớp đã được xác nhận mở.");
            await using var transaction = await _unitOfWork.BeginTransactionAsync();
            await _unitOfWork.LockClassSessionAsync(classIds[0]);
            await _unitOfWork.LockFeeAsync(id);
            var fee = await _unitOfWork.GenericRepository<Fee>().GetByIdAsync(f => f.Id == id, disabledTracking: false);
            if (fee == null) throw new KeyNotFoundException("Không tìm thấy học phí.");
            if (!SchoolProject.Utilities.TuitionPolicy.CanReconcile(fee) || vm.Amount != fee.TotalAmount)
                throw new FeeOperationException("Khoản phí không đủ điều kiện đối soát hoặc số tiền không khớp.");
            var valid = await _unitOfWork.GenericRepository<Enroll>().Query().AnyAsync(e =>
                e.StudentId == fee.StudentId && e.SubjectId == fee.SubjectId && e.SessionId == fee.SessionId &&
                e.ClassSessionId == classIds[0] && e.ClassSession != null &&
                (e.Status == EnrollStatus.Approved || e.Status == EnrollStatus.Completed || e.Status == EnrollStatus.Failed) &&
                (e.ClassSession.Status == ClassSessionStatus.Confirmed || e.ClassSession.Status == ClassSessionStatus.InProgress ||
                 e.ClassSession.Status == ClassSessionStatus.Completed));
            if (!valid) throw new FeeOperationException("Lớp không còn đủ điều kiện đối soát.");
            var (sepay, vnpay) = await LoadSettlementPayments(id);
            var review = SchoolProject.Utilities.SettlementReviewPolicy.Review(fee, sepay, vnpay);
            if (review.BlockReason != null)
                throw new FeeOperationException(review.BlockReason);
            if (await _unitOfWork.GenericRepository<FeeSettlementEvidence>().ExistsAsync(x => x.FeeId == id))
                throw new FeeOperationException("Khoản thu đã có chứng từ đối soát.");
            _unitOfWork.GenericRepository<FeeSettlementEvidence>().Add(new FeeSettlementEvidence
            {
                FeeId = id, FileName = checkedFile.FileName, ContentType = checkedFile.ContentType,
                SizeBytes = attachment.Length, Data = attachment, CreatedAt = DateTime.Now
            });
            fee.FundsStatus = "Transferred";
            fee.TransferredAt = DateTime.Now;
            fee.SettlementReference = reference;
            _audit.Record($"Đối soát học phí: fee={id}; amount={vm.Amount}; reference={reference}; method={fee.PaymentMethod}; evidence={checkedFile.FileName}; bytes={attachment.Length}");
            await _unitOfWork.SaveAsync();
            await transaction.CommitAsync();
            return new FeeViewModel(fee) { SettlementReference = fee.SettlementReference };
        }

        // ============================================================
        // DELETE FEE
        // ============================================================

        public async Task<bool> DeleteFee(int id)
        {
            await using var transaction = await _unitOfWork.BeginTransactionAsync();
            await _unitOfWork.LockFeeAsync(id);
            var repository = _unitOfWork.GenericRepository<Fee>();
            var fee = await repository.GetByIdAsync(x => x.Id == id, disabledTracking: false);
            if (fee == null) return false;
            if (await _unitOfWork.GenericRepository<Enroll>().Query().AnyAsync(e =>
                e.StudentId == fee.StudentId && e.SubjectId == fee.SubjectId && e.SessionId == fee.SessionId &&
                e.Status == EnrollStatus.Registered))
                throw new FeeOperationException("Không xóa khoản phí của lượt đăng ký còn hiệu lực.");

            // Học phí là chứng từ tài chính: chỉ được xóa khi chưa phát sinh bất kỳ giao dịch nào.
            if (fee.Status != "Unpaid" && fee.Status != "Cancelled")
            {
                throw new FeeOperationException(
                    "Chỉ được xóa học phí chưa thanh toán hoặc đã hủy.");
            }

            if (fee.FundsStatus != "NotReceived" ||
                !string.IsNullOrEmpty(fee.TransactionId))
            {
                throw new FeeOperationException(
                    "Học phí đã phát sinh giao dịch, không thể xóa.");
            }

            bool hasPayments =
                await _unitOfWork.GenericRepository<VnPayPayment>()
                    .ExistsAsync(x => x.FeeId == id) ||
                await _unitOfWork.GenericRepository<SePayPayment>()
                    .ExistsAsync(x => x.FeeId == id);

            if (hasPayments)
            {
                throw new FeeOperationException(
                    "Học phí đã có lịch sử giao dịch thanh toán, không thể xóa. " +
                    "Hãy chuyển trạng thái sang Cancelled.");
            }

            _audit.Record(
                $"Xóa học phí {fee.Id} (SV {fee.StudentId}, trạng thái {fee.Status}).");

            repository.Delete(fee);
            await _unitOfWork.SaveAsync();
            await transaction.CommitAsync();
            return true;
        }


        // ============================================================
        // STUDENT GET MY FEES
        // ============================================================

        public async Task<List<FeeViewModel>> GetMyFees(
            string userId)
        {
            // --------------------------------------------------------
            // Tìm Student theo KeyId
            // --------------------------------------------------------

            var studentRepository =
                _unitOfWork.GenericRepository<Student>();

            var student = studentRepository
                .GetAll(filter: x =>
                    x.KeyId == userId &&
                    !x.IsDeleted)
                .FirstOrDefault();

            if (student == null)
            {
                throw new FeeOperationException(
                    "Không tìm thấy sinh viên.");
            }


            // --------------------------------------------------------
            // Lấy Fee của Student
            // --------------------------------------------------------

            var feeRepository =
                _unitOfWork.GenericRepository<Fee>();

            var fees = feeRepository
                .GetAll(filter: x =>
                    x.StudentId == student.Id, include: q => q.Include(f => f.Subject).Include(f => f.Session))
                .ToList();


            return fees
                .Select(x => new FeeViewModel(x))
                .ToList();
        }


        // ============================================================
        // STUDENT GET MY FEE BY ID
        // ============================================================

        public async Task<FeeViewModel?> GetMyFee(
            string userId,
            int feeId)
        {
            // --------------------------------------------------------
            // Tìm Student
            // --------------------------------------------------------

            var studentRepository =
                _unitOfWork.GenericRepository<Student>();

            var student = studentRepository
                .GetAll(filter: x =>
                    x.KeyId == userId &&
                    !x.IsDeleted)
                .FirstOrDefault();

            if (student == null)
            {
                throw new FeeOperationException(
                    "Không tìm thấy sinh viên.");
            }


            // --------------------------------------------------------
            // Tìm Fee
            // --------------------------------------------------------

            var feeRepository =
                _unitOfWork.GenericRepository<Fee>();

            var fee = await feeRepository
                .GetByIdAsync(x =>
                    x.Id == feeId &&
                    x.StudentId == student.Id, include: q => q.Include(f => f.Subject).Include(f => f.Session));

            if (fee == null)
            {
                return null;
            }


            return new FeeViewModel(fee);
        }
    }
}