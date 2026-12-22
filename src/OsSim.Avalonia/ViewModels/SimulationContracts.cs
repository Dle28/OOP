using CommunityToolkit.Mvvm.ComponentModel;
using OsSim.Domain.Simulation;

namespace OsSim.Avalonia.ViewModels;

public enum SimulationArea { Cpu, Synchronization, Memory, ResourceAllocation, CpuMemory }

public enum MetricTone { Primary, Success, Warning, Danger }

public sealed record SelectionOption<T>(T Value, string Label);

public sealed record MetricCardVisual(string Label, string Value, string Detail, MetricTone Tone);

public sealed record SimulationActionVisual(
    string StepLabel, string Title, string Description, string Explanation, MetricTone Tone, int ActivePseudocodeIndex = 0);

public sealed record PseudocodeLineVisual(int LineNumber, string Code, bool IsActive);

public sealed record QuizOptionVisual(string Key, string Label, bool IsCorrect, bool IsSelected, bool IsRevealed);

public sealed record QuizPromptVisual(string Question, IReadOnlyList<QuizOptionVisual> Options, string? Feedback, bool IsAnswered);

public sealed partial class SimulationNavigationItem(SimulationArea area, string title, string description) : ObservableObject
{
    public SimulationArea Area { get; } = area;
    public string Title { get; } = title;
    public string Description { get; } = description;
    [ObservableProperty] private bool isSelected;
    public bool IsCpu => Area == SimulationArea.Cpu;
    public bool IsSync => Area == SimulationArea.Synchronization;
    public bool IsMemory => Area == SimulationArea.Memory;
    public bool IsBanker => Area == SimulationArea.ResourceAllocation;
    public bool IsCpuMemory => Area == SimulationArea.CpuMemory;
}

public interface ISimulationAreaViewModel
{
    SimulationArea Area { get; }
    string Title { get; }
    string Subtitle { get; }
    string VirtualClockLabel { get; }
    string ConfigurationStatusLabel { get; }
    string ConfigurationStatusColor { get; }
    string ConfigurationWarningText { get; }
    string AppliedConfigurationSummary { get; }
    string ConfigurationChangesSummary { get; }
    object ActivePlayback { get; }
    SimulationActionVisual CurrentAction { get; }
    IReadOnlyList<MetricCardVisual> MetricCards { get; }
    IReadOnlyList<PseudocodeLineVisual> PseudocodeSteps { get; }
    IReadOnlyList<SimulationEvent> Events { get; }
    QuizPromptVisual? CurrentQuiz { get; }
    void AnswerQuiz(string option);
}

public static class SimulationActionNarrator
{
    public static IReadOnlyList<PseudocodeLineVisual> GetPseudocode(SimulationArea area, int activeIndex)
    {
        string[] lines = area switch
        {
            SimulationArea.Cpu =>
            [
                "1. Nhận tiến trình đến / hoàn tất I/O vào Ready",
                "2. Hết quantum / preemption → trả về Ready",
                "3. Ready rỗng → CPU rỗi hoặc chờ I/O",
                "4. Chọn tiến trình tiếp theo theo policy",
                "5. Đổi PID → cộng Context Switch overhead",
                "6. Chạy 1 tick CPU, cập nhật Gantt",
                "7. Chờ I/O hoặc Terminated"
            ],
            SimulationArea.Synchronization =>
            [
                "1. Chọn tác nhân (tiến trình) Sẵn sàng",
                "2. Thực thi lệnh kế tiếp tại PC",
                "3. Xin khóa wait(S): trống → cấp; bận → Chờ",
                "4. Vào vùng găng (đọc/ghi/dùng buffer)",
                "5. Nhả khóa signal(S): đánh thức FIFO",
                "6. Kiểm tra vòng chờ (Deadlock)"
            ],
            SimulationArea.Memory =>
            [
                "1. Tách địa chỉ ảo → (VPN, Offset)",
                "2. Tra TLB cache",
                "3. TLB Hit → ghép PFN + Offset",
                "4. TLB Miss → tra Bảng trang",
                "5. Page Fault → chọn victim, Swap",
                "6. Cập nhật R/M, Bảng trang & TLB"
            ],
            SimulationArea.ResourceAllocation =>
            [
                "1. Work ← Available, Finish[i] ← false",
                "2. Tìm tiến trình Need[i] ≤ Work",
                "3. Work ← Work + Allocation[i]",
                "4. Finish[i] ← true, thêm safe sequence",
                "5. Không tìm thấy → UNSAFE",
                "6. Tất cả xong → SAFE STATE"
            ],
            _ =>
            [
                "1. CPU phát 1 tick thực thi",
                "2. Ánh xạ (PID, VPN) → trang toàn cục",
                "3. Tra TLB → bảng trang",
                "4. Page Fault → thay trang & penalty",
                "5. Cập nhật đồng bộ Gantt + KPI"
            ]
        };

        return lines.Select((c, i) => new PseudocodeLineVisual(i + 1, c, i == activeIndex)).ToArray();
    }

    public static SimulationActionVisual Describe(SimulationArea area, SimulationEvent? ev, bool isDeadlocked = false)
    {
        if (area == SimulationArea.Synchronization && isDeadlocked)
            return new("DEADLOCK", "Phát hiện bế tắc", ev?.Description ?? "Không còn tiến trình sẵn sàng.",
                "Đồ thị chờ có chu trình gây bế tắc (Deadlock).", MetricTone.Danger, 5);
        if (ev is null)
            return new("SẴN SÀNG", "Mô phỏng đã sẵn sàng", "Chưa có bước nào được phát lại.",
                "Nhấn Tiến hoặc Phát để quan sát từng bước.", MetricTone.Primary, 0);

        var (title, explanation, tone, line) = ev.Code switch
        {
            "ARRIVAL" or "IO_COMPLETE" => ("Vào hàng đợi Ready", "Tiến trình sẵn sàng tranh chấp CPU.", MetricTone.Primary, 0),
            "DISPATCH" => ("Cấp CPU cho tiến trình", "Lấy tiến trình từ Ready Queue lên lõi CPU.", MetricTone.Success, 3),
            "CPU_TICK" => ("Thực thi 1 tick CPU", "Giảm burst còn lại và vẽ thêm lên Gantt.", MetricTone.Primary, 5),
            "AGING_BOOST" => ("Aging tăng ưu tiên", "Giúp tiến trình chờ lâu không bị starvation.", MetricTone.Success, 3),
            "CONTEXT_SWITCH" => ("Đổi ngữ cảnh", "Cộng overhead khi đổi PID trên CPU.", MetricTone.Warning, 4),
            "PREEMPT" or "QUANTUM_EXPIRED" or "QUEUE_DEMOTE" => ("Nhường CPU", "Trả tiến trình về Ready Queue.", MetricTone.Warning, 1),
            "CPU_IDLE" or "IO_WAIT" => ("CPU rỗi / chờ I/O", "Tiến tới mốc hoàn tất hoặc đến kế tiếp.", MetricTone.Warning, 2),
            "IO_REQUEST" => ("Chuyển sang chờ I/O", "Nhường CPU cho tiến trình khác.", MetricTone.Warning, 6),
            "COMPLETED" or "TERMINATED" => ("Hoàn tất", "Cập nhật số liệu kết thúc.", MetricTone.Success, 6),
            "BLOCK" => ("Tiến trình bị chặn", "Đưa vào hàng đợi FIFO của tài nguyên.", MetricTone.Warning, 2),
            "WAKE" or "RELEASE" or "SIGNAL" => ("Nhả / đánh thức FIFO", "Tài nguyên được cấp lại theo thứ tự chờ.", MetricTone.Success, 4),
            "SAFE_STEP" => ("Bước an toàn (Need ≤ Work)", "Thu hồi Allocation về Work.", MetricTone.Success, 2),
            "UNSAFE_STATE" => ("Trạng thái UNSAFE", "Không tìm được tiến trình hoàn tất tiếp.", MetricTone.Danger, 4),
            "TLBHIT" or "TlbHit" => ("TLB Hit", "Đi tắt sang PFN không cần tra bảng trang.", MetricTone.Success, 2),
            "PAGETABLEHIT" or "PageTableHit" => ("Page Table Hit", "Trang có sẵn trong RAM.", MetricTone.Success, 3),
            "PAGEFAULT" or "PageFault" => ("Page Fault", "Cần nạp hoặc thay trang trong RAM.", MetricTone.Warning, 4),
            "SWAP_OUT_DIRTY" => ("Ghi trả trang bẩn (M=1)", "Dirty Bit bật nên cần ghi ra đĩa.", MetricTone.Danger, 5),
            _ => (ev.Code, "Snapshot mới phản ánh thay đổi vừa xảy ra.", MetricTone.Primary, 0)
        };
        return new($"BƯỚC {ev.Sequence}", title, ev.Description, explanation, tone, line);
    }
}
