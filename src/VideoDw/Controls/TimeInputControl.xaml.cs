using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace VideoDw.Controls;

public partial class TimeInputControl : UserControl
{
    public static readonly DependencyProperty LabelProperty =
        DependencyProperty.Register(nameof(Label), typeof(string), typeof(TimeInputControl), new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty HoursProperty =
        DependencyProperty.Register(
            nameof(Hours),
            typeof(string),
            typeof(TimeInputControl),
            new FrameworkPropertyMetadata(string.Empty, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));

    public static readonly DependencyProperty MinutesProperty =
        DependencyProperty.Register(
            nameof(Minutes),
            typeof(string),
            typeof(TimeInputControl),
            new FrameworkPropertyMetadata(string.Empty, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));

    public static readonly DependencyProperty SecondsProperty =
        DependencyProperty.Register(
            nameof(Seconds),
            typeof(string),
            typeof(TimeInputControl),
            new FrameworkPropertyMetadata(string.Empty, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));

    public TimeInputControl()
    {
        InitializeComponent();
        DataObject.AddPastingHandler(HoursBox, OnPasteDigitsOnly);
        DataObject.AddPastingHandler(MinutesBox, OnPasteDigitsOnly);
        DataObject.AddPastingHandler(SecondsBox, OnPasteDigitsOnly);
    }

    public string Label
    {
        get => (string)GetValue(LabelProperty);
        set => SetValue(LabelProperty, value);
    }

    public string Hours
    {
        get => (string)GetValue(HoursProperty);
        set => SetValue(HoursProperty, value);
    }

    public string Minutes
    {
        get => (string)GetValue(MinutesProperty);
        set => SetValue(MinutesProperty, value);
    }

    public string Seconds
    {
        get => (string)GetValue(SecondsProperty);
        set => SetValue(SecondsProperty, value);
    }

    private void OnDigitPreviewTextInput(object sender, TextCompositionEventArgs e)
    {
        foreach (var ch in e.Text)
        {
            if (!char.IsAsciiDigit(ch))
            {
                e.Handled = true;
                return;
            }
        }
    }

    private void OnPasteDigitsOnly(object sender, DataObjectPastingEventArgs e)
    {
        if (!e.DataObject.GetDataPresent(DataFormats.Text))
        {
            e.CancelCommand();
            return;
        }

        var raw = e.DataObject.GetData(DataFormats.Text) as string ?? string.Empty;
        var digits = new string(raw.Where(char.IsAsciiDigit).Take(2).ToArray());
        if (digits.Length == 0)
        {
            e.CancelCommand();
            return;
        }

        if (sender is TextBox tb)
        {
            e.CancelCommand();
            tb.Text = digits;
            tb.CaretIndex = tb.Text.Length;
        }
    }

    private void OnSegmentPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Space)
        {
            e.Handled = true;
            return;
        }

        if (sender is not TextBox tb)
        {
            return;
        }

        if (e.Key == Key.Up)
        {
            StepSegment(tb, +1);
            e.Handled = true;
        }
        else if (e.Key == Key.Down)
        {
            StepSegment(tb, -1);
            e.Handled = true;
        }
    }

    private void OnSegmentMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (sender is TextBox tb && tb.IsKeyboardFocused)
        {
            StepSegment(tb, e.Delta > 0 ? +1 : -1);
            e.Handled = true;
        }
    }

    private void StepSegment(TextBox tb, int delta)
    {
        var max = ReferenceEquals(tb, HoursBox) ? 99 : 59;
        var current = int.TryParse(tb.Text, NumberStyles.None, CultureInfo.InvariantCulture, out var parsed)
            ? parsed
            : 0;

        var next = current + delta;
        if (next > max)
        {
            next = 0;
        }
        else if (next < 0)
        {
            next = max;
        }

        tb.Text = next.ToString("D2", CultureInfo.InvariantCulture);
        tb.CaretIndex = tb.Text.Length;
    }

    private void OnSegmentTextChanged(object sender, TextChangedEventArgs e)
    {
        if (sender is not TextBox tb || !tb.IsKeyboardFocused)
        {
            return;
        }

        if (tb.Text.Length == 2)
        {
            if (ReferenceEquals(tb, HoursBox))
            {
                MinutesBox.Focus();
            }
            else if (ReferenceEquals(tb, MinutesBox))
            {
                SecondsBox.Focus();
            }
        }
    }

    private void OnSegmentGotFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (sender is TextBox tb)
        {
            tb.SelectAll();
        }
    }

    private void OnSegmentLostFocus(object sender, RoutedEventArgs e)
    {
        if (sender is not TextBox tb || string.IsNullOrWhiteSpace(tb.Text))
        {
            return;
        }

        if (int.TryParse(tb.Text, NumberStyles.None, CultureInfo.InvariantCulture, out var val))
        {
            var max = ReferenceEquals(tb, HoursBox) ? 99 : 59;
            if (val <= max && tb.Text.Length == 1)
            {
                tb.Text = val.ToString("D2", CultureInfo.InvariantCulture);
            }
        }
    }
}
