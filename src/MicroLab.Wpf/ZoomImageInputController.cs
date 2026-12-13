using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace MicroLab.Wpf;

/// <summary>
/// Centralizes WPF input subscriptions for ZoomImageView. The view supplies its domain-specific
/// handlers; this object owns routing, handled-events behavior and subscription lifetime.
/// </summary>
internal sealed class ZoomImageInputController : IDisposable
{
    private readonly ZoomImageView _view;
    private readonly ScrollBar _horizontalScrollBar;
    private readonly ScrollBar _verticalScrollBar;
    private readonly MouseWheelEventHandler _wheel;
    private readonly MouseButtonEventHandler _mouseDown;
    private readonly MouseEventHandler _mouseMove;
    private readonly MouseButtonEventHandler _mouseUp;
    private readonly MouseEventHandler _lostCapture;
    private readonly RoutedPropertyChangedEventHandler<double> _horizontalValueChanged;
    private readonly RoutedPropertyChangedEventHandler<double> _verticalValueChanged;
    private bool _disposed;

    public ZoomImageInputController(ZoomImageView view, ScrollBar horizontalScrollBar, ScrollBar verticalScrollBar,
        MouseWheelEventHandler wheel, MouseButtonEventHandler mouseDown, MouseEventHandler mouseMove,
        MouseButtonEventHandler mouseUp, MouseEventHandler lostCapture,
        RoutedPropertyChangedEventHandler<double> horizontalValueChanged,
        RoutedPropertyChangedEventHandler<double> verticalValueChanged)
    {
        _view = view;
        _horizontalScrollBar = horizontalScrollBar;
        _verticalScrollBar = verticalScrollBar;
        _wheel = wheel;
        _mouseDown = mouseDown;
        _mouseMove = mouseMove;
        _mouseUp = mouseUp;
        _lostCapture = lostCapture;
        _horizontalValueChanged = horizontalValueChanged;
        _verticalValueChanged = verticalValueChanged;

        _view.PreviewMouseWheel += _wheel;
        _view.AddHandler(Mouse.PreviewMouseDownEvent, _mouseDown, handledEventsToo: true);
        _view.AddHandler(Mouse.PreviewMouseMoveEvent, _mouseMove, handledEventsToo: true);
        _view.AddHandler(Mouse.PreviewMouseUpEvent, _mouseUp, handledEventsToo: true);
        _view.LostMouseCapture += _lostCapture;
        _horizontalScrollBar.ValueChanged += _horizontalValueChanged;
        _verticalScrollBar.ValueChanged += _verticalValueChanged;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _view.PreviewMouseWheel -= _wheel;
        _view.RemoveHandler(Mouse.PreviewMouseDownEvent, _mouseDown);
        _view.RemoveHandler(Mouse.PreviewMouseMoveEvent, _mouseMove);
        _view.RemoveHandler(Mouse.PreviewMouseUpEvent, _mouseUp);
        _view.LostMouseCapture -= _lostCapture;
        _horizontalScrollBar.ValueChanged -= _horizontalValueChanged;
        _verticalScrollBar.ValueChanged -= _verticalValueChanged;
    }
}
