using System.Globalization;
using System.Windows;
using System.Windows.Media;
using OsSim.Wpf.ViewModels;

namespace OsSim.Wpf.Views;

public sealed class CpuMemoryKpiTable : FrameworkElement
{
    public static readonly DependencyProperty RowsProperty = DependencyProperty.Register(
        nameof(Rows), typeof(IReadOnlyList<CpuMemoryKpi>), typeof(CpuMemoryKpiTable),
        new FrameworkPropertyMetadata(null,
            FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

    private const double RowHeight = 28;
    private static readonly string[] Headers =
        ["Tổ hợp", "Thời gian ảo (tick)", "Lỗi trang", "Hit", "Lượt chuyển", "Chờ TB (tick)"];

    public IReadOnlyList<CpuMemoryKpi>? Rows
    {
        get => (IReadOnlyList<CpuMemoryKpi>?)GetValue(RowsProperty);
        set => SetValue(RowsProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize) =>
        new(0, RowHeight * (1 + (Rows?.Count ?? 0)));

    protected override void OnRender(DrawingContext drawing)
    {
        base.OnRender(drawing);
        if (ActualWidth < Headers.Length * 10)
        {
            return;
        }

        DrawRow(drawing, Headers, 0, true);
        var index = 1;
        foreach (var row in Rows ?? [])
        {
            var culture = CultureInfo.CurrentCulture;
            DrawRow(drawing,
                [row.Variant, row.VirtualTicks.ToString(culture), row.Faults.ToString(culture), row.Hits.ToString(culture),
                    row.Switches.ToString(culture), row.AverageWait?.ToString("0.###", culture) ?? "—"],
                index++, false);
        }
    }

    private void DrawRow(DrawingContext drawing, IReadOnlyList<string> values, int row, bool isHeader)
    {
        var y = row * RowHeight;
        var background = isHeader || row % 2 == 0
            ? TryFindResource("SurfaceSoftBrush") as Brush ?? Brushes.WhiteSmoke
            : Brushes.White;
        drawing.DrawRectangle(background, null, new Rect(0, y, ActualWidth, RowHeight));
        var cellWidth = ActualWidth / Headers.Length;
        var typeface = new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal,
            isHeader ? FontWeights.SemiBold : FontWeights.Normal, FontStretches.Normal);
        for (var col = 0; col < values.Count; col++)
        {
            var text = new FormattedText(values[col], CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
                typeface, 12, Brushes.Black, VisualTreeHelper.GetDpi(this).PixelsPerDip)
            {
                MaxTextWidth = cellWidth - 10,
                MaxLineCount = 1,
                Trimming = TextTrimming.CharacterEllipsis
            };
            drawing.DrawText(text, new Point(col * cellWidth + 5, y + (RowHeight - text.Height) / 2));
        }
    }
}
