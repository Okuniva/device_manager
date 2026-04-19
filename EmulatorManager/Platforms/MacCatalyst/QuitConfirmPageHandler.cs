using System.Linq;
using Foundation;
using Microsoft.Maui.Handlers;
using ObjCRuntime;
using UIKit;
using EmulatorManager.Views;

namespace EmulatorManager.Platforms.MacCatalyst;

public static class QuitConfirmPageHandler
{
    public static void Setup()
    {
        PageHandler.Mapper.AppendToMapping("Content", (handler, view) =>
        {
            if (view is not QuitConfirmPage page)
                return;
            if (handler.PlatformView is not UIView platformView)
                return;
            if (platformView.Subviews.OfType<QuitConfirmKeyOverlay>().Any())
                return;

            var overlay = new QuitConfirmKeyOverlay(page);
            overlay.TranslatesAutoresizingMaskIntoConstraints = false;
            platformView.AddSubview(overlay);
            NSLayoutConstraint.ActivateConstraints(new[]
            {
                overlay.LeadingAnchor.ConstraintEqualTo(platformView.LeadingAnchor),
                overlay.TrailingAnchor.ConstraintEqualTo(platformView.TrailingAnchor),
                overlay.TopAnchor.ConstraintEqualTo(platformView.TopAnchor),
                overlay.BottomAnchor.ConstraintEqualTo(platformView.BottomAnchor)
            });
            overlay.BecomeFirstResponder();
        });
    }
}

[Register("QuitConfirmKeyOverlay")]
internal class QuitConfirmKeyOverlay : UIView
{
    private readonly QuitConfirmPage _page;

    public QuitConfirmKeyOverlay(QuitConfirmPage page) : base(CoreGraphics.CGRect.Empty)
    {
        _page = page;
        BackgroundColor = UIColor.Clear;
    }

    public override bool CanBecomeFirstResponder => true;

    public override UIKeyCommand[] KeyCommands => new[]
    {
        UIKeyCommand.Create((NSString)"\r", (UIKeyModifierFlags)0, new Selector("quitAction:")),
        UIKeyCommand.Create((NSString)"\u001B", (UIKeyModifierFlags)0, new Selector("cancelAction:"))
    };

    [Export("quitAction:")]
    private void QuitAction(UIKeyCommand _) =>
        Microsoft.Maui.Controls.Application.Current?.Dispatcher.Dispatch(_page.InvokeQuit);

    [Export("cancelAction:")]
    private void CancelAction(UIKeyCommand _) =>
        Microsoft.Maui.Controls.Application.Current?.Dispatcher.Dispatch(_page.InvokeCancel);

    public override UIView? HitTest(CoreGraphics.CGPoint point, UIEvent? uievent) =>
        null;
}
