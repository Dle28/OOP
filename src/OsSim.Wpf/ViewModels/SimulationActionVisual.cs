using OsSim.Domain.Simulation;

namespace OsSim.Wpf.ViewModels;

/// <summary>
/// Presentation-only explanation for the latest action in a simulation snapshot.
/// </summary>
public sealed record SimulationActionVisual(
    string StepLabel,
    string Title,
    string Description,
    string Explanation,
    MetricTone Tone,
    long PulseVersion = 0,
    int ActivePseudocodeIndex = 0);

public sealed record PseudocodeLineVisual(int LineNumber, string Code, bool IsActive);

public sealed record QuizOptionVisual(string Key, string Label, bool IsCorrect, bool IsSelected, bool IsRevealed);

public sealed record QuizPromptVisual(
    string Question,
    IReadOnlyList<QuizOptionVisual> Options,
    string? Feedback,
    bool IsAnswered);

/// <summary>
/// Translates domain events into short learning cues and pseudocode step highlights without changing simulation state.
/// </summary>
public static class SimulationActionNarrator
{
    public static IReadOnlyList<PseudocodeLineVisual> GetPseudocode(SimulationArea area, int activeLineIndex)
    {
        string[] lines = area switch
        {
            SimulationArea.Cpu =>
            [
                "1. Nhận tiến trình đến / hoàn tất I/O vào Ready",
                "2. Hết quantum hoặc bị preemption → trả về Ready",
                "3. Ready rỗng → CPU rỗi hoặc chờ I/O",
                "4. Chọn tiến trình tiếp theo theo policy",
                "5. Đổi PID → cộng Context Switch overhead",
                "6. Chạy 1 tick CPU, cập nhật Gantt",
                "7. Chuyển chờ I/O hoặc kết thúc (Terminated)"
            ],
            SimulationArea.Synchronization =>
            [
                "1. Chọn actor Ready (tay hoặc tự động)",
                "2. Thực thi thao tác kế tiếp tại PC",
                "3. wait(S): tài nguyên trống → cấp; bận → Block",
                "4. Đọc/ghi vùng găng hoặc buffer hữu hạn",
                "5. signal(S) / release(): đánh thức FIFO",
                "6. Kiểm tra đồ thị chờ (chu trình deadlock)"
            ],
            SimulationArea.Memory =>
            [
                "1. Tách địa chỉ ảo → (VPN, Offset)",
                "2. Tra TLB cache",
                "3. TLB Hit → ghép PFN + Offset",
                "4. TLB Miss → tra Bảng trang (Page Table)",
                "5. Page Fault → chọn victim (nếu đầy), Swap",
                "6. Cập nhật bit R/M, Bảng trang & TLB"
            ],
            SimulationArea.ResourceAllocation =>
            [
                "1. Khởi tạo Work ← Available, Finish[i] ← false",
                "2. Tìm tiến trình chưa xong có Need[i] ≤ Work",
                "3. Nếu có: Work ← Work + Allocation[i]",
                "4. Đánh dấu Finish[i] ← true, thêm vào sequence",
                "5. Không tìm thấy → kết luận UNSAFE",
                "6. Mọi tiến trình xong → SAFE STATE"
            ],
            SimulationArea.CpuMemory =>
            [
                "1. CPU chọn tiến trình & phát 1 tick thực thi",
                "2. Ánh xạ (PID, VPN) → địa chỉ trang toàn cục",
                "3. Tra TLB (nếu bật) → bảng trang",
                "4. Nếu Page Fault → thay trang & cộng penalty",
                "5. Cập nhật đồng bộ Gantt + KPI 4 tổ hợp"
            ],
            _ => []
        };

        return lines.Select((text, index) => new PseudocodeLineVisual(index + 1, text, index == activeLineIndex)).ToArray();
    }

    public static SimulationActionVisual Describe(
        SimulationArea area,
        SimulationEvent? simulationEvent,
        bool isDeadlocked = false)
    {
        if (area == SimulationArea.Synchronization && isDeadlocked)
        {
            return new SimulationActionVisual(
                "DEADLOCK",
                "Không còn actor nào có thể tiếp tục",
                simulationEvent?.Description ?? "Các actor còn việc nhưng không actor nào ở trạng thái sẵn sàng.",
                "Các actor đang chờ tài nguyên do những actor khác giữ; đồ thị chờ cho thấy chu trình gây bế tắc.",
                MetricTone.Danger,
                simulationEvent?.Sequence ?? 1,
                ActivePseudocodeIndex: 5);
        }

        if (simulationEvent is null)
        {
            var (title, description, explanation) = area switch
            {
                SimulationArea.Cpu => (
                    "Kịch bản CPU đã sẵn sàng",
                    "Chưa có bước nào được phát lại.",
                    "Nhấn Tiến hoặc Phát để xem tiến trình được chọn và cập nhật trên Gantt."),
                SimulationArea.Synchronization => (
                    "Kịch bản đồng bộ đã sẵn sàng",
                    "Các actor đang ở trạng thái ban đầu.",
                    "Nhấn trực tiếp thẻ Actor Sẵn sàng hoặc bấm Tiến để chạy 1 bước nguyên tử."),
                SimulationArea.ResourceAllocation => (
                    "Kịch bản Banker đã sẵn sàng",
                    "Safety check chưa thực hiện bước đầu tiên.",
                    "Theo dõi Need ≤ Work để hiểu vì sao một tiến trình có thể hoàn tất an toàn."),
                SimulationArea.CpuMemory => (
                    "Thí nghiệm CPU → Bộ nhớ sẵn sàng",
                    "Bốn tổ hợp chính sách đã sẵn sàng chạy song song.",
                    "Mỗi bước tiến 1 lượt truy cập trang để so sánh FCFS/RR × FIFO/LRU."),
                _ => (
                    "Kịch bản bộ nhớ đã sẵn sàng",
                    "Chưa có địa chỉ nào được truy cập.",
                    "Tiến từng bước để thấy đường dịch địa chỉ, TLB, bảng trang, RAM và swap cập nhật."),
            };

            return new SimulationActionVisual("SẴN SÀNG", title, description, explanation, MetricTone.Primary, ActivePseudocodeIndex: 0);
        }

        var (actionTitle, explanationText, tone, lineIndex) = (area, simulationEvent.Code) switch
        {
            (SimulationArea.Cpu, "ARRIVAL") => (
                "Tiến trình vào hàng đợi Ready",
                "Đến thời điểm này, tiến trình mới được phép cạnh tranh CPU theo thuật toán đã chọn.",
                MetricTone.Primary, 0),
            (SimulationArea.Cpu, "IO_COMPLETE") => (
                "Hoàn tất I/O, quay lại Ready",
                "Tiến trình đã xong pha chờ I/O và trở lại tranh chấp CPU.",
                MetricTone.Success, 0),
            (SimulationArea.Cpu, "DISPATCH") => (
                "Bộ lập lịch cấp CPU",
                "Tiến trình được lấy khỏi Ready Queue để chạy trên lõi xử lý.",
                MetricTone.Success, 3),
            (SimulationArea.Cpu, "CPU_TICK") => (
                "CPU thực thi tiến trình",
                "Burst còn lại giảm và thời gian ảo tiến lên; Gantt ghi lại khoảng chạy này.",
                MetricTone.Primary, 5),
            (SimulationArea.Cpu, "AGING_BOOST") => (
                "Priority Aging tăng ưu tiên",
                "Tiến trình chờ quá lâu được cải thiện mức ưu tiên để tránh bị đói (starvation).",
                MetricTone.Success, 3),
            (SimulationArea.Cpu, "CONTEXT_SWITCH") => (
                "CPU đang đổi ngữ cảnh",
                "Khoảng overhead được tính trước khi tiến trình đã chọn bắt đầu chạy.",
                MetricTone.Warning, 4),
            (SimulationArea.Cpu, "PREEMPT") => (
                "Tiến trình nhường CPU",
                "Một tiến trình có thứ tự ưu tiên tốt hơn đã đến; tiến trình đang chạy trở về Ready.",
                MetricTone.Warning, 1),
            (SimulationArea.Cpu, "QUANTUM_EXPIRED") or (SimulationArea.Cpu, "QUEUE_DEMOTE") => (
                "Hết lát thời gian quantum",
                "Nếu chưa hoàn tất, tiến trình nhường CPU (và hạ mức hàng đợi nếu là MLFQ).",
                MetricTone.Warning, 1),
            (SimulationArea.Cpu, "CPU_IDLE") or (SimulationArea.Cpu, "IO_WAIT") => (
                "CPU không có tiến trình chạy",
                "Không có tiến trình Ready; thời gian ảo tiến tới mốc đến hoặc hoàn tất I/O tiếp theo.",
                MetricTone.Warning, 2),
            (SimulationArea.Cpu, "IO_REQUEST") => (
                "Chuyển sang chờ I/O",
                "Tiến trình hoàn tất pha CPU burst hiện tại và giải phóng CPU để thực hiện I/O.",
                MetricTone.Warning, 6),
            (SimulationArea.Cpu, "COMPLETED") => (
                "Tiến trình hoàn tất",
                "Toàn bộ CPU/I/O burst đã dùng hết; tiến trình rời hệ thống và cập nhật metric.",
                MetricTone.Success, 6),

            (SimulationArea.Synchronization, "PRODUCE") => (
                "Producer đưa sản phẩm vào buffer",
                "Một ô trống được dùng; sản phẩm mới có thể đánh thức consumer đang chờ.",
                MetricTone.Success, 3),
            (SimulationArea.Synchronization, "CONSUME") => (
                "Consumer lấy sản phẩm khỏi buffer",
                "Buffer có thêm ô trống để producer tiếp tục; thứ tự lấy tuân theo hàng đợi.",
                MetricTone.Success, 3),
            (SimulationArea.Synchronization, "BLOCK") => (
                "Actor bị chặn",
                "Tài nguyên cần dùng chưa sẵn sàng nên actor được đưa vào hàng đợi chờ.",
                MetricTone.Warning, 2),
            (SimulationArea.Synchronization, "WAKE") => (
                "Đánh thức actor đang chờ",
                "Tài nguyên được nhả và actor đầu hàng đợi FIFO được phép tiếp tục.",
                MetricTone.Success, 4),
            (SimulationArea.Synchronization, "ACQUIRE") => (
                "Actor lấy được tài nguyên",
                "Quyền sở hữu tài nguyên được ghi vào snapshot trước khi actor tiếp tục.",
                MetricTone.Primary, 2),
            (SimulationArea.Synchronization, "RELEASE") => (
                "Actor nhả tài nguyên",
                "Tài nguyên trở nên khả dụng; hàng đợi chờ có thể được xét để đánh thức actor.",
                MetricTone.Success, 4),
            (SimulationArea.Synchronization, "SIGNAL") => (
                "Actor phát tín hiệu",
                "Semaphore báo rằng một điều kiện tài nguyên đã thay đổi.",
                MetricTone.Primary, 4),
            (SimulationArea.Synchronization, "THINK") => (
                "Triết gia đang suy nghĩ",
                "Actor chưa giữ đũa nên chưa tranh chấp tài nguyên với các actor khác.",
                MetricTone.Primary, 1),
            (SimulationArea.Synchronization, "EAT") => (
                "Triết gia bắt đầu ăn",
                "Actor đã lấy đủ tài nguyên cần thiết để thực hiện một lượt ăn.",
                MetricTone.Success, 3),
            (SimulationArea.Synchronization, "READ_ENTER") or (SimulationArea.Synchronization, "READ") or (SimulationArea.Synchronization, "READ_EXIT") => (
                "Reader truy cập dữ liệu chung",
                "Nhiều reader có thể đọc song song khi không có writer giữ khóa ghi.",
                MetricTone.Primary, 3),
            (SimulationArea.Synchronization, "WRITE") => (
                "Writer ghi độc quyền",
                "Writer giữ khóa rw_mutex để đảm bảo không có reader/writer nào truy cập cùng lúc.",
                MetricTone.Warning, 3),
            (SimulationArea.Synchronization, "CUSTOMER_SIT") or (SimulationArea.Synchronization, "BARBER_CALL") or (SimulationArea.Synchronization, "HAIRCUT") => (
                "Tiệm cắt tóc xử lý khách",
                "Khách vào ghế chờ hữu hạn hoặc thợ cắt tóc phục vụ từng người theo FIFO.",
                MetricTone.Success, 3),
            (SimulationArea.Synchronization, "CUSTOMER_LEAVE") => (
                "Hết ghế chờ — khách rời đi",
                "Khi số ghế trống bằng 0, khách mới không được đưa vào hàng đợi.",
                MetricTone.Warning, 2),
            (SimulationArea.Synchronization, "UNIT_COMPLETED") or (SimulationArea.Synchronization, "TERMINATED") => (
                "Actor hoàn tất công việc",
                "Tiến độ actor tăng và trạng thái được chiếu lại lên màn hình.",
                MetricTone.Success, 5),

            (SimulationArea.ResourceAllocation, "SAFE_STEP") => (
                "Tiến trình có thể hoàn tất an toàn",
                "Need không vượt Work hiện tại; sau khi hoàn tất, Allocation được trả về Work.",
                MetricTone.Success, 2),
            (SimulationArea.ResourceAllocation, "UNSAFE_STATE") => (
                "Không tìm thấy bước an toàn",
                "Không tiến trình chưa hoàn tất nào có Need ≤ Work; trạng thái được kết luận unsafe.",
                MetricTone.Danger, 4),

            (SimulationArea.Memory, "TLBHIT") => (
                "Địa chỉ được tìm thấy trong TLB",
                "Ánh xạ trang đã có trong cache dịch địa chỉ nên bỏ qua bảng trang.",
                MetricTone.Success, 2),
            (SimulationArea.Memory, "PAGETABLEHIT") => (
                "Bảng trang tìm thấy ánh xạ",
                "TLB miss nhưng trang vẫn ở RAM; ánh xạ được nạp lại vào TLB.",
                MetricTone.Success, 3),
            (SimulationArea.Memory, "PAGEFAULT") => (
                "Xảy ra lỗi trang",
                "Trang chưa có trong RAM nên hệ thống phải nạp trang vào một frame.",
                MetricTone.Warning, 4),
            (SimulationArea.Memory, "PAGE_REPLACEMENT") => (
                "Một frame RAM được thay trang",
                "Khi RAM đầy, policy chọn trang nạn nhân để nhường frame cho trang mới.",
                MetricTone.Warning, 4),
            (SimulationArea.Memory, "SWAP_OUT_DIRTY") => (
                "Trang bẩn (M=1) bị ghi ra đĩa",
                "Trang đã bị sửa đổi (Dirty Bit = 1) nên cần write-back trước khi giải phóng frame.",
                MetricTone.Danger, 5),
            (SimulationArea.Memory, "SWAP_OUT") => (
                "Trang rời khỏi RAM",
                "Trang nạn nhân rời RAM; nếu trang sạch (M=0) hệ thống không tốn chi phí ghi đĩa.",
                MetricTone.Warning, 5),
            (SimulationArea.Memory, "SWAP_IN") => (
                "Trang được nạp lại từ swap",
                "Trang được truy cập lại và chuyển từ swap disk mô phỏng vào frame RAM.",
                MetricTone.Success, 4),

            (SimulationArea.CpuMemory, "TlbHit") => (
                "TLB Hit trên luồng liên hợp",
                "Tiến trình chạy tick CPU và lấy ánh xạ trang ngay từ TLB.",
                MetricTone.Success, 2),
            (SimulationArea.CpuMemory, "PageTableHit") => (
                "Hit bảng trang (không lỗi trang)",
                "Trang đang nằm sẵn trong frame RAM chung giữa các tiến trình.",
                MetricTone.Success, 2),
            (SimulationArea.CpuMemory, "PageFault") => (
                "Lỗi trang trên luồng liên hợp",
                "Cần nạp trang vào pool frame chung; nếu bật Penalty, tiến trình sẽ bị chặn.",
                MetricTone.Warning, 3),

            _ => ("Trạng thái mô phỏng thay đổi", "Snapshot mới phản ánh hành động vừa xảy ra.", MetricTone.Primary, 0),
        };

        return new SimulationActionVisual(
            $"BƯỚC {simulationEvent.Sequence}",
            actionTitle,
            simulationEvent.Description,
            explanationText,
            tone,
            simulationEvent.Sequence,
            lineIndex);
    }
}
