using System;
using System.Drawing;
using System.Windows.Forms;

namespace RidgeKey.App
{
    /// <summary>
    /// Small alert in the app's own style: app icon, a bold question or statement, one line of
    /// detail, and buttons named after what they do. Grows with its text. Esc always cancels.
    /// </summary>
    internal sealed class MacAlert : MacWindow
    {
        private const int WidthUnits = 400;
        private const int TextLeft = 92;
        private const int TextWidth = WidthUnits - TextLeft - 24;
        private const TextFormatFlags Wrap = TextFormatFlags.WordBreak | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;

        internal MacAlert(string title, string detail, string confirmText, bool destructive, string cancelText)
        {
            Text = "RidgeKey";

            Font titleFont = UiTheme.Text(14f, true);
            Font detailFont = UiTheme.Text(13f);
            var room = new Size(UiTheme.Px(TextWidth), int.MaxValue);
            int titleHeight = TextRenderer.MeasureText(title, titleFont, room, Wrap).Height + UiTheme.Px(2);
            int detailHeight = TextRenderer.MeasureText(detail, detailFont, room, Wrap).Height + UiTheme.Px(2);

            int titleTop = UiTheme.Px(22);
            int detailTop = titleTop + titleHeight + UiTheme.Px(6);
            int textBottom = Math.Max(detailTop + detailHeight, UiTheme.Px(76));
            int buttonTop = textBottom + UiTheme.Px(18);
            ClientSize = new Size(UiTheme.Px(WidthUnits), TitleBarHeight + buttonTop + UiTheme.Px(36 + 17));

            Content.Controls.Add(new AppIconView { Bounds = UiTheme.Box(20, 18, 60, 60) });

            Label titleLabel = UiTheme.MakeLabel(title, titleFont, UiTheme.TextPrimary, TextLeft, 0, TextWidth, 0);
            titleLabel.Top = titleTop;
            titleLabel.Height = titleHeight;
            Content.Controls.Add(titleLabel);

            Label detailLabel = UiTheme.MakeLabel(detail, detailFont, UiTheme.TextMuted, TextLeft, 0, TextWidth, 0);
            detailLabel.Top = detailTop;
            detailLabel.Height = detailHeight;
            Content.Controls.Add(detailLabel);

            AccessibleDescription = detail;

            var confirm = new SignButton
            {
                Text = confirmText,
                Kind = destructive ? SignButtonKind.Danger : SignButtonKind.Primary,
                DialogResult = DialogResult.OK,
                Bounds = new Rectangle(UiTheme.Px(WidthUnits - 131), buttonTop, UiTheme.Px(110), UiTheme.Px(36)),
                TabIndex = 1
            };
            Content.Controls.Add(confirm);
            AcceptButton = confirm;

            if (cancelText != null)
            {
                var cancel = new SignButton
                {
                    Text = cancelText,
                    Kind = SignButtonKind.Secondary,
                    DialogResult = DialogResult.Cancel,
                    Bounds = new Rectangle(UiTheme.Px(WidthUnits - 131 - 116), buttonTop, UiTheme.Px(110), UiTheme.Px(36)),
                    TabIndex = 0
                };
                Content.Controls.Add(cancel);
                CancelButton = cancel;

                // Return must never delete something by accident.
                if (destructive)
                {
                    AcceptButton = cancel;
                    ActiveControl = cancel;
                }
                else
                {
                    ActiveControl = confirm;
                }
            }
            else
            {
                CancelButton = confirm;
            }
        }

        /// <summary>Asks a question; true when the user chose <paramref name="confirmText"/>.</summary>
        public static bool Confirm(Form owner, string title, string detail, string confirmText, bool destructive = false)
        {
            return ShowAlert(owner, new MacAlert(title, detail, confirmText, destructive, "Cancel")) == DialogResult.OK;
        }

        /// <summary>Tells the user something, with a single OK button.</summary>
        public static void Inform(Form owner, string title, string detail)
        {
            ShowAlert(owner, new MacAlert(title, detail, "OK", false, null));
        }

        private static DialogResult ShowAlert(Form owner, MacAlert alert)
        {
            using (alert)
            {
                if (owner != null)
                {
                    alert.TopMost = owner.TopMost;
                    alert.StartPosition = FormStartPosition.CenterParent;
                    return alert.ShowDialog(owner);
                }

                // Opened from the tray: there is no owner window to come forward with.
                alert.ShowInTaskbar = true;
                alert.Shown += delegate { alert.Activate(); };
                return alert.ShowDialog();
            }
        }
    }
}
