using Avalonia.Controls;
using FreeformHelper.UI.Services;

namespace FreeformHelper.UI.Views;

public sealed partial class CadLoadSpinnerWindow : Window, IDisposable
{
    private readonly CadLoadSpinnerLifetime _lifetime;

    public CadLoadSpinnerWindow()
        : this(null)
    {
    }

    internal CadLoadSpinnerWindow(CadLoadSpinnerWindowOptions? options)
    {
        _lifetime = new CadLoadSpinnerLifetime(this, options, ApplyRequest);
        InitializeComponent();
        Opened += OnOpened;
        Closed += OnClosed;
    }

    private void OnOpened(object? sender, EventArgs e)
    {
        _lifetime.Start();
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        _lifetime.Dispose();
    }

    private void PositionFromOwnerBounds(int ownerLeft, int ownerTop, int ownerWidth, int ownerHeight)
    {
        if (RenderScaling <= 0)
        {
            return;
        }

        var widthPx = Math.Max(1, (int)Math.Round(Bounds.Width * RenderScaling, MidpointRounding.AwayFromZero));
        var heightPx = Math.Max(1, (int)Math.Round(Bounds.Height * RenderScaling, MidpointRounding.AwayFromZero));
        var left = ownerLeft + Math.Max(0, (ownerWidth - widthPx) / 2);
        var top = ownerTop + Math.Max(0, (ownerHeight - heightPx) / 2);
        Position = new Avalonia.PixelPoint(left, top);
    }

    internal void ApplyRequest(CadLoadSpinnerRequest request)
    {
        switch (request.Command)
        {
            case CadLoadSpinnerIpcProtocol.PingCommand:
                break;
            case CadLoadSpinnerIpcProtocol.ShowCommand:
                PositionFromOwnerBounds(request.OwnerLeft, request.OwnerTop, request.OwnerWidth, request.OwnerHeight);
                if (!IsVisible)
                {
                    Show();
                }

                SpinnerWindowStyles.ApplyWindowPresentationContract(this);
                Topmost = true;
                Opacity = 1;
                break;
            case CadLoadSpinnerIpcProtocol.HideCommand:
                if (IsVisible)
                {
                    Hide();
                }
                break;
            case CadLoadSpinnerIpcProtocol.ShutdownCommand:
                Close();
                break;
        }
    }

    public void Dispose()
    {
        _lifetime.Dispose();
        GC.SuppressFinalize(this);
    }
}
