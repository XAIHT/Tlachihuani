// Tlachihuani — Angela López Mendoza · XAIHT
// Camera-off resize check on the same disposable window and independent UI queues as AbsoluteWindowLockChecks.
using System.Runtime.InteropServices;
using HandGI.App;

internal static class NativeResizeChecks
{
    internal static async Task Verify(Form target, nint handle, WindowGestureActions actions)
    {
        CheckIndependentEdges();
        var policy = new SmallWindow();
        var screen = WindowGestureActions.PhysicalBounds(handle);
        long sequence = 0;
        GestureFrame Pair(float spread)
        {
            float near = .5f - spread * .5f, far = 1 - near;
            return new(++sequence, 40_000 + 33 * sequence,
                Contact(1, GestureHandCondition.FrontLeftFrame, far, near),
                Contact(2, GestureHandCondition.BackRightFrame, near, far));
        }

        static GestureHandSample Contact(int track, string sign, float x, float y) => new(true, track, null, 0, x, y)
        {
            Corner = GestureHandCondition.Corner(sign), CornerHeld = GestureHandCondition.Corner(sign),
            CornerPoint = (x, y)
        };

        async Task Expect(Rectangle expected, string label)
        {
            Rectangle actual = default;
            for (int i = 0; i < 50; i++)
            {
                if (actions.IsHoldingCorners && WindowGestureActions.TryVisibleFrame(handle, out actual, out _, out _) &&
                    actual == expected) return;
                await Task.Delay(20);
            }
            throw new InvalidOperationException($"{label} expected {expected}, saw {actual}, requested {actions.CornersWanted}. {actions.LastResult.Message}");
        }

        try
        {
            target.Invoke(() =>
            {
                policy.AssignHandle(handle);
                target.WindowState = FormWindowState.Maximized;
            });
            await Task.Delay(350);
            await AbsoluteWindowLockChecks.FocusOwned(target, handle);
            var completion = new GestureCompletion(Guid.NewGuid(), Guid.NewGuid(), "Resize", GestureDesktopAction.ResizeWindow,
                Guid.NewGuid(), GestureHandCondition.FrontLeftFrame, GestureHandCondition.BackRightFrame, 1, 2,
                LeftLock: true, RightLock: true);
            var result = actions.Execute(completion, Pair(0), true, expectedForeground: handle);
            if (!result.Success) throw new InvalidOperationException(result.Message);
            var small = new Rectangle(screen.Left + (screen.Width + 1) / 2 - 5, screen.Top + (screen.Height + 1) / 2 - 5, 10, 10);
            await Expect(small, "One lock from maximized");
            Console.WriteLine($"PASS cross-thread two-hand lock at the 10 x 10 physical-pixel floor: {small}");

            async Task Hold(float spread)
            {
                for (int i = 0; i < 28; i++)
                {
                    actions.UpdateMove(Pair(spread), true);
                    await Task.Delay(20);
                }
            }
            await Hold(1);
            await Expect(screen, "Full display");
            // The target takes longer to draw the first shrink than HandGI waits before sending
            // its next request. The old full-screen rectangle must never become a new size limit.
            target.Invoke(() => { policy.DelayNextSize = true; });
            actions.UpdateMove(Pair(.7f), true);
            await Task.Delay(280);
            await Hold(0);
            if (target.Invoke(() => policy.DelayNextSize)) throw new InvalidOperationException("Delayed resize did not run.");
            await Expect(small, "Shrink after a delayed resize");
            Console.WriteLine("PASS cross-thread growth to the entire display and shrink after slow target response.");

            actions.Cancel();
            await AbsoluteWindowLockChecks.FocusOwned(target, handle);
            var configured = completion with
            {
                Token = Guid.NewGuid(),
                LeftMotion = new() { MinimumHeight = 124, MaximumGrabSeconds = 5 },
                RightMotion = new() { MinimumWidth = 188, MaximumGrabSeconds = 1 }
            };
            result = actions.Execute(configured, Pair(0), true, expectedForeground: handle);
            if (!result.Success) throw new InvalidOperationException(result.Message);
            await Expect(new Rectangle(small.Left - 89, small.Top - 57, 188, 124), "Different minimums per sign");
            // The right sign expires after 1000 ms. The left sign would hold for 5000 ms.
            for (int i = 1; i <= 31; i++)
            {
                actions.UpdateMove(Pair(0), true);
                if (actions.IsHoldingCorners != (i * 33 < 1000))
                    throw new InvalidOperationException($"Two-hand hold limit failed after {i * 33} ms: {actions.LastResult.Message}");
            }
            Console.WriteLine("PASS native per-sign width, height and shortest two-hand time limit.");
        }
        finally
        {
            actions.Cancel();
            target.Invoke(() => policy.ReleaseHandle());
        }
    }

    private static void CheckIndependentEdges()
    {
        var immediate = new GestureMotionSettings { DisplayResponseMilliseconds = 0, FastResponseMilliseconds = 0 };
        var slow = new GestureMotionSettings { DisplayResponseMilliseconds = 250, FastResponseMilliseconds = 100 };
        if (WindowGestureActions.DisplayWeight(.016, .5, immediate) != 1 ||
            WindowGestureActions.DisplayWeight(.016, 1, slow) <= WindowGestureActions.DisplayWeight(.016, 0, slow))
            throw new InvalidOperationException("Sign-specific display response ignored.");
        var first = new Edges(100, 100, 300, 300);
        var target = new Edges(200, 200, 400, 400);
        var area = new Edges(0, 0, 1000, 1000);
        Edges Follow(Edges next, bool leftUpper, bool fixedSize = false) =>
            WindowGestureActions.ApproachCorners(first, next, area, (90, 70), !fixedSize, leftUpper, (1, 1), (.25, .5));
        if (Follow(target, true) != new Edges(200, 200, 325, 350) ||
            Follow(target, false) != new Edges(200, 150, 325, 400))
            throw new InvalidOperationException("A hand changed the response of the opposite corner.");
        var constrained = Follow(new(600, 600, 800, 800), true);
        var dialog = Follow(target, false, fixedSize: true);
        if (constrained != new Edges(600, 600, 690, 670) || dialog.Width != first.Width || dialog.Height != first.Height)
            throw new InvalidOperationException("Different display responses crossed corners or resized a fixed dialog.");
        var huge = new GestureMotionSettings { MinimumWidth = 4096, MinimumHeight = 4096 };
        if (WindowGestureActions.ResizeMinimum(huge, slow, new Size(800, 600), (1000, 90)) != (1000, 600))
            throw new InvalidOperationException("Configured minimum exceeded the screen or overrode the application's own bounds.");
        Console.WriteLine("PASS independent edge response, both diagonals, native limits and no crossover.");
    }

    // This check owns the test form. It accepts extremely small dimensions without changing its chrome.
    internal sealed class SmallWindow : NativeWindow
    {
        internal bool DelayNextSize;
        protected override void WndProc(ref Message m)
        {
            const int windowPosChanging = 0x0046, getMinMaxInfo = 0x0024;
            if (m.Msg == windowPosChanging && DelayNextSize)
            {
                DelayNextSize = false;
                Thread.Sleep((int)GestureMotionSettings.Default.ResizeWaitMilliseconds + 100);
            }
            // This tiny test surface accepts application-requested sizes below the normal
            // caption minimum. A regular captioned Form checks again in DefWindowProc
            // (WM_WINDOWPOSCHANGING), even after WM_GETMINMAXINFO supplied a smaller limit.
            // Do not modify the proposed position or size. The production driver must send it.
            // Own all the pixels of this test surface. A caption can take up the entire
            // client area at tiny sizes and change the nonclient insets mid-resize.
            const int calculateClientRectangle = 0x0083;
            if (m.Msg is windowPosChanging or calculateClientRectangle) { m.Result = IntPtr.Zero; return; }
            base.WndProc(ref m);
            if (m.Msg == getMinMaxInfo)
            {
                // ptMinTrackSize is the fourth POINT of MINMAXINFO.
                Marshal.StructureToPtr(new Point(1, 1), m.LParam + 3 * Marshal.SizeOf<Point>(), false);
            }
        }
    }
}
