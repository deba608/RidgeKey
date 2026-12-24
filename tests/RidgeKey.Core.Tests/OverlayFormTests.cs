using System.Windows.Forms;
using RidgeKey.App;
using Xunit;

namespace RidgeKey.Core.Tests
{
    public sealed class OverlayFormTests
    {
        // Regression: setting Bounds in the constructor raised OnResize before the
        // "Use Windows lock" button existed, so every lock attempt failed with
        // "Could not create the lock overlay".
        [Fact]
        public void Constructor_CoversEveryScreen_WithoutThrowing()
        {
            foreach (Screen screen in Screen.AllScreens)
            {
                using (var form = new OverlayForm(screen.Primary, screen))
                {
                    Assert.Equal(screen.Bounds, form.Bounds);
                    form.SetStatus("Place your finger on the scanner", StatusTone.Normal);
                }
            }
        }
    }
}
