using SchoolProject.Models;
using SchoolProject.Repositories;
using SchoolProject.ViewModels;

namespace SchoolProject.Servies
{
    public class FeeService: IFeeService
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly IAuditService _audit;

        // Các trạng thái Admin được phép đặt thủ công. "Pending" do hệ thống quản lý.
        private static readonly string[] ManualFeeStatuses =
        {
            "Unpaid", "Paid", "Overdue", "Cancelled"
        };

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
                .GetAll()
                .ToList();

            return fees
                .Select(x => new FeeViewModel(x))
                .ToList();
        }


        // ============================================================
        // GET FEE BY ID
        // ============================================================

        public async Task<FeeViewModel?> GetFeeById(int id)
        {
            var repository =
                _unitOfWork.GenericRepository<Fee>();

            var fee = await repository
                .GetByIdAsync(x => x.Id == id);

            if (fee == null)
            {
                return null;
            }

            return new FeeViewModel(fee);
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

            if (student == null)
            {
                throw new Exception(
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
                throw new Exception(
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
                throw new Exception(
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
                    x.SessionId == vm.SessionId)
                .FirstOrDefault();

            if (enroll == null)
            {
                throw new Exception(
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
                throw new Exception(
                    "Không tìm thấy mức học phí của năm học.");
            }


            // --------------------------------------------------------
            // 6. Lấy số tín chỉ
            // --------------------------------------------------------

            int credits = subject.Credits;

            if (credits <= 0)
            {
                throw new Exception(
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
                throw new Exception(
                    "Sinh viên đã có học phí cho môn học này.");
            }


            // --------------------------------------------------------
            // 10. Tạo Fee
            // --------------------------------------------------------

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

                PaymentStartDate = DateTime.MinValue,
                DueDate = vm.DueDate,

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
                throw new Exception(
                    "Không thể tạo học phí.");
            }


            return new FeeViewModel(result);
        }


        // ============================================================
        // UPDATE FEE
        // ============================================================

        public async Task<FeeViewModel> UpdateFee(
            int id,
            UpdateFeeViewModel vm)
        {
            var repository =
                _unitOfWork.GenericRepository<Fee>();

            var fee = await repository
                .GetByIdAsync(x => x.Id == id);

            if (fee == null)
            {
                throw new Exception(
                    "Không tìm thấy học phí.");
            }


            // --------------------------------------------------------
            // Update DueDate
            // --------------------------------------------------------

            fee.DueDate = vm.DueDate;


            // --------------------------------------------------------
            // Update Status
            // --------------------------------------------------------

            // Trước đây Admin có thể gán BẤT KỲ chuỗi nào làm trạng thái (kể cả "Paid" cho khoản
            // đã nhận/chưa nhận tiền qua cổng thanh toán) mà không để lại dấu vết nào.
            var newStatus = (vm.Status ?? string.Empty).Trim();

            if (!ManualFeeStatuses.Contains(newStatus))
            {
                throw new Exception(
                    "Trạng thái học phí không hợp lệ. " +
                    "Giá trị cho phép: " + string.Join(", ", ManualFeeStatuses) + ".");
            }

            bool hasGatewayMoney =
                !string.IsNullOrEmpty(fee.TransactionId) ||
                fee.FundsStatus != "NotReceived";

            if (hasGatewayMoney && newStatus != fee.Status)
            {
                throw new Exception(
                    "Học phí đã phát sinh giao dịch qua cổng thanh toán nên không thể đổi trạng thái " +
                    "thủ công. Vui lòng xử lý đối soát/hoàn tiền.");
            }

            var oldStatus = fee.Status;

            if (newStatus == "Paid" && oldStatus != "Paid")
            {
                // Ghi nhận thu thủ công (tiền mặt)
                fee.PaymentMethod ??= "CASH";
                fee.PaidAt = DateTime.Now;
            }
            else if (oldStatus == "Paid" && newStatus != "Paid")
            {
                // Chỉ tới được đây với khoản thu thủ công (khoản qua cổng thanh toán đã bị chặn ở trên)
                fee.PaymentMethod = null;
                fee.PaidAt = null;
            }

            fee.Status = newStatus;

            _audit.Record(
                $"Cập nhật học phí {fee.Id} (SV {fee.StudentId}): trạng thái {oldStatus} -> {newStatus}.");


            // --------------------------------------------------------
            // Update
            // --------------------------------------------------------

            repository.Update(fee);


            // --------------------------------------------------------
            // Save
            // --------------------------------------------------------

            _unitOfWork.Save();


            return new FeeViewModel(fee);
        }


        // ============================================================
        // DELETE FEE
        // ============================================================

        public async Task<bool> DeleteFee(int id)
        {
            var repository =
                _unitOfWork.GenericRepository<Fee>();

            var fee = await repository
                .GetByIdAsync(x => x.Id == id);

            if (fee == null)
            {
                throw new Exception(
                    "Không tìm thấy học phí.");
            }


            // Học phí là chứng từ tài chính: chỉ được xóa khi chưa phát sinh bất kỳ giao dịch nào.
            if (fee.Status != "Unpaid" && fee.Status != "Cancelled")
            {
                throw new Exception(
                    "Chỉ được xóa học phí chưa thanh toán hoặc đã hủy.");
            }

            if (fee.FundsStatus != "NotReceived" ||
                !string.IsNullOrEmpty(fee.TransactionId))
            {
                throw new Exception(
                    "Học phí đã phát sinh giao dịch, không thể xóa.");
            }

            bool hasPayments =
                await _unitOfWork.GenericRepository<VnPayPayment>()
                    .ExistsAsync(x => x.FeeId == id) ||
                await _unitOfWork.GenericRepository<SePayPayment>()
                    .ExistsAsync(x => x.FeeId == id);

            if (hasPayments)
            {
                throw new Exception(
                    "Học phí đã có lịch sử giao dịch thanh toán, không thể xóa. " +
                    "Hãy chuyển trạng thái sang Cancelled.");
            }

            _audit.Record(
                $"Xóa học phí {fee.Id} (SV {fee.StudentId}, trạng thái {fee.Status}).");

            repository.Delete(fee);

            _unitOfWork.Save();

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
                throw new Exception(
                    "Không tìm thấy sinh viên.");
            }


            // --------------------------------------------------------
            // Lấy Fee của Student
            // --------------------------------------------------------

            var feeRepository =
                _unitOfWork.GenericRepository<Fee>();

            var fees = feeRepository
                .GetAll(filter: x =>
                    x.StudentId == student.Id)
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
                throw new Exception(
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
                    x.StudentId == student.Id);

            if (fee == null)
            {
                return null;
            }


            return new FeeViewModel(fee);
        }
    }
}