using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace SDVGLauncher.Controls;

/// <summary>Рисует кастомный прицел в центре контрола (оверлей поверх Minecraft).</summary>
public class CrosshairControl : Control
{
    public static readonly StyledProperty<string> ShapeProperty =
        AvaloniaProperty.Register<CrosshairControl, string>(nameof(Shape), "Крест");

    public static readonly StyledProperty<string> ColorHexProperty =
        AvaloniaProperty.Register<CrosshairControl, string>(nameof(ColorHex), "#FFFFFF");

    public static readonly StyledProperty<double> CrossSizeProperty =
        AvaloniaProperty.Register<CrosshairControl, double>(nameof(CrossSize), 10d);

    public static readonly StyledProperty<double> CrossGapProperty =
        AvaloniaProperty.Register<CrosshairControl, double>(nameof(CrossGap), 4d);

    public static readonly StyledProperty<double> CrossThicknessProperty =
        AvaloniaProperty.Register<CrosshairControl, double>(nameof(CrossThickness), 2d);

    public static readonly StyledProperty<bool> HasOutlineProperty =
        AvaloniaProperty.Register<CrosshairControl, bool>(nameof(HasOutline), true);

    static CrosshairControl()
    {
        AffectsRender<CrosshairControl>(
            ShapeProperty, ColorHexProperty, CrossSizeProperty,
            CrossGapProperty, CrossThicknessProperty, HasOutlineProperty);
    }

    public string Shape { get => GetValue(ShapeProperty); set => SetValue(ShapeProperty, value); }
    public string ColorHex { get => GetValue(ColorHexProperty); set => SetValue(ColorHexProperty, value); }
    public double CrossSize { get => GetValue(CrossSizeProperty); set => SetValue(CrossSizeProperty, value); }
    public double CrossGap { get => GetValue(CrossGapProperty); set => SetValue(CrossGapProperty, value); }
    public double CrossThickness { get => GetValue(CrossThicknessProperty); set => SetValue(CrossThicknessProperty, value); }
    public bool HasOutline { get => GetValue(HasOutlineProperty); set => SetValue(HasOutlineProperty, value); }

    public override void Render(DrawingContext context)
    {
        base.Render(context);

        var w = Bounds.Width;
        var h = Bounds.Height;
        if (w <= 0 || h <= 0) return;

        var cx = Math.Round(w / 2);
        var cy = Math.Round(h / 2);
        var shape = string.IsNullOrWhiteSpace(Shape) ? "Крест" : Shape;
        var color = Color.TryParse(string.IsNullOrWhiteSpace(ColorHex) ? "#FFFFFF" : ColorHex, out var c)
            ? c
            : Colors.White;

        var brush = new SolidColorBrush(color);
        var outlineBrush = new SolidColorBrush(Color.FromArgb(210, 0, 0, 0));
        var t = Math.Clamp(CrossThickness, 0.5, 14);
        var size = Math.Clamp(CrossSize, 0, 90);
        var gap = Math.Clamp(CrossGap, 0, 70);
        var outline = HasOutline;

        var pen = new Pen(brush, t, lineCap: PenLineCap.Round);
        var outPen = new Pen(outlineBrush, t + 2.6, lineCap: PenLineCap.Round);

        void Line(double x1, double y1, double x2, double y2)
        {
            if (Math.Abs(x1 - x2) < 0.01 && Math.Abs(y1 - y2) < 0.01) return;
            if (outline) context.DrawLine(outPen, new Point(x1, y1), new Point(x2, y2));
            context.DrawLine(pen, new Point(x1, y1), new Point(x2, y2));
        }

        void Cross()
        {
            Line(cx - gap, cy, cx - gap - size, cy);
            Line(cx + gap, cy, cx + gap + size, cy);
            Line(cx, cy - gap, cx, cy - gap - size);
            Line(cx, cy + gap, cx, cy + gap + size);
        }

        void Dot(double radius)
        {
            if (outline)
                context.DrawEllipse(outlineBrush, null, new Point(cx, cy), radius + 1.3, radius + 1.3);
            context.DrawEllipse(brush, null, new Point(cx, cy), radius, radius);
        }

        switch (shape)
        {
            case "Точка":
                Dot(Math.Max(1.5, t));
                break;

            case "Круг":
            {
                var r = Math.Max(1.5, gap + size);
                if (outline)
                    context.DrawEllipse(null, outPen, new Point(cx, cy), r, r);
                context.DrawEllipse(null, pen, new Point(cx, cy), r, r);
                break;
            }

            case "Крест с точкой":
                Cross();
                Dot(Math.Max(1.2, t * 0.65));
                break;

            default:
                Cross();
                break;
        }
    }
}
