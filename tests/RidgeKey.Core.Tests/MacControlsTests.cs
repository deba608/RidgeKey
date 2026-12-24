using System.Reflection;
using System.Windows.Forms;
using RidgeKey.App;
using Xunit;

namespace RidgeKey.Core.Tests
{
    public sealed class MacControlsTests
    {
        // Regression: ButtonBase is opaque by default, so the background was never painted and
        // pieces of other controls showed around the rounded buttons and switches.
        [Fact]
        public void RoundedButtons_PaintTheirBackground()
        {
            foreach (Control control in new Control[] { new SignButton(), new MacToggle() })
            {
                using (control)
                {
                    MethodInfo getStyle = typeof(Control).GetMethod("GetStyle", BindingFlags.Instance | BindingFlags.NonPublic);
                    Assert.False((bool)getStyle.Invoke(control, new object[] { ControlStyles.Opaque }));
                }
            }
        }
    }
}
