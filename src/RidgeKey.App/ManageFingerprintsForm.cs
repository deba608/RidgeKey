using System;
using System.Drawing;
using System.Windows.Forms;
using RidgeKey.Core;

namespace RidgeKey.App
{
    /// <summary>Lists enrolled fingerprints and lets the user delete any of them.</summary>
    internal sealed class ManageFingerprintsForm : MacWindow
    {
        private const int RowHeight = 60;
        private const int ListTop = 92;

        private readonly EnrollmentStore _store;
        private readonly GroupPanel _rowsPanel;
        private readonly Label _emptyLabel;
        private readonly Label _subtitle;
        private readonly Control _rule;
        private readonly SignButton _closeButton;

        public ManageFingerprintsForm(EnrollmentStore store)
        {
            _store = store;

            Text = "Manage Fingerprints";
            TopMost = true;
            SetContentSize(460, 352);

            Content.Controls.Add(UiTheme.MakeLabel("Fingerprints", UiTheme.Heading(20f), UiTheme.TextPrimary, 24, 20, 412, 30));
            _subtitle = UiTheme.MakeLabel(
                string.Empty,
                UiTheme.Text(13f),
                UiTheme.TextMuted,
                24,
                54,
                412,
                22);
            Content.Controls.Add(_subtitle);

            _rowsPanel = new GroupPanel
            {
                Bounds = UiTheme.Box(24, ListTop, 412, RowHeight),
                SeparatorInset = UiTheme.Px(56)
            };
            Content.Controls.Add(_rowsPanel);

            _emptyLabel = UiTheme.MakeLabel(
                "No fingerprints are enrolled yet.\r\nChoose Enroll Fingerprint\u2026 from the tray menu to add one.",
                UiTheme.Text(13f),
                UiTheme.TextMuted,
                0,
                0,
                412,
                RowHeight + 20,
                ContentAlignment.MiddleCenter);
            _emptyLabel.Visible = false;

            _rule = UiTheme.Rule(0, 288, 460);
            Content.Controls.Add(_rule);

            _closeButton = new SignButton
            {
                Text = "Done",
                Kind = SignButtonKind.Primary,
                Bounds = UiTheme.Box(329, 302, 110, 36)
            };
            _closeButton.Click += delegate { Close(); };
            Content.Controls.Add(_closeButton);
            CancelButton = _closeButton;
            AcceptButton = _closeButton;

            RefreshRows();
        }

        /// <summary>Fits the window to the list, so one finger does not leave an empty gap.</summary>
        private void LayoutFooter()
        {
            int count = _store.Fingers == null ? 0 : _store.Fingers.Count;
            _subtitle.Text = count >= TemplateStore.MaxFingers
                ? "All " + TemplateStore.MaxFingers + " fingers are enrolled. Delete one to replace it."
                : "Up to " + TemplateStore.MaxFingers + " fingers can be enrolled. Add more from the tray menu.";

            _rule.Top = _rowsPanel.Bottom + UiTheme.Px(22);
            _closeButton.Top = _rule.Top + UiTheme.Px(13);
            ClientSize = new Size(ClientSize.Width, TitleBarHeight + _rule.Top + UiTheme.Px(62));
        }

        private void RefreshRows()
        {
            _rowsPanel.SuspendLayout();
            while (_rowsPanel.Controls.Count > 0)
            {
                Control old = _rowsPanel.Controls[0];
                _rowsPanel.Controls.Remove(old);
                if (old != _emptyLabel)
                {
                    old.Dispose();
                }
            }

            _rowsPanel.ClearSeparators();

            bool any = _store.Fingers != null && _store.Fingers.Count > 0;
            if (!any)
            {
                _rowsPanel.Height = UiTheme.Px(RowHeight + 20);
                _emptyLabel.Bounds = new Rectangle(0, 0, _rowsPanel.Width, _rowsPanel.Height);
                _emptyLabel.Visible = true;
                _rowsPanel.Controls.Add(_emptyLabel);
                _rowsPanel.ResumeLayout();
                LayoutFooter();
                return;
            }

            int y = 0;
            int rowH = UiTheme.Px(RowHeight);
            var fingers = _store.Fingers.ToArray();
            for (int i = 0; i < fingers.Length; i++)
            {
                StoredFinger finger = fingers[i];
                string label = finger.Label;
                StoredFinger captured = finger;

                var badge = new FingerBadge
                {
                    Bounds = new Rectangle(UiTheme.Px(14), y + (rowH - UiTheme.Px(32)) / 2, UiTheme.Px(32), UiTheme.Px(32))
                };
                _rowsPanel.Controls.Add(badge);

                int samples = finger.Templates == null ? 0 : finger.Templates.Count;
                string created = finger.CreatedUtc == default(DateTime)
                    ? string.Empty
                    : "  \u00b7  added " + finger.CreatedUtc.ToLocalTime().ToString("d MMM yyyy");

                var nameLabel = UiTheme.MakeLabel(label, UiTheme.Text(13f, true), UiTheme.TextPrimary, 56, 0, 230, 20);
                nameLabel.Top = y + UiTheme.Px(11);
                _rowsPanel.Controls.Add(nameLabel);

                var detailLabel = UiTheme.MakeLabel(samples + " encrypted samples" + created, UiTheme.Text(11.5f), UiTheme.TextMuted, 56, 0, 240, 18);
                detailLabel.Top = y + UiTheme.Px(31);
                _rowsPanel.Controls.Add(detailLabel);

                var deleteButton = new SignButton
                {
                    Text = "Delete\u2026",
                    Kind = SignButtonKind.Danger,
                    AccessibleName = "Delete " + label,
                    Font = UiTheme.Text(12.5f, true),
                    Bounds = new Rectangle(_rowsPanel.Width - UiTheme.Px(14 + 84) + SignButton.FocusPad, y + (rowH - UiTheme.Px(32)) / 2, UiTheme.Px(84), UiTheme.Px(32))
                };
                deleteButton.Click += delegate { DeleteFinger(captured); };
                _rowsPanel.Controls.Add(deleteButton);

                y += rowH;
                if (i < fingers.Length - 1)
                {
                    _rowsPanel.AddSeparator(y);
                }
            }

            _rowsPanel.Height = Math.Max(rowH, y);
            _rowsPanel.ResumeLayout();
            _rowsPanel.Invalidate();
            LayoutFooter();
        }

        /// <summary>Accent-tinted circle with the fingerprint mark.</summary>
        private sealed class FingerBadge : MacControl
        {
            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                var r = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
                using (var b = new SolidBrush(UiTheme.Alpha(UiTheme.Accent, UiTheme.IsLight ? 0.12f : 0.2f)))
                {
                    g.FillEllipse(b, r);
                }

                UiTheme.DrawFingerprint(g, RectangleF.Inflate(r, -Width * 0.24f, -Height * 0.24f), UiTheme.Accent, Math.Max(1.2f, Width * 0.045f));
            }
        }

        private void DeleteFinger(StoredFinger finger)
        {
            if (!MacAlert.Confirm(
                this,
                "Delete \"" + finger.Label + "\"?",
                "You will not be able to unlock with this fingerprint until you enroll it again.",
                "Delete",
                true))
            {
                return;
            }

            int index = _store.Fingers.IndexOf(finger);
            if (index < 0)
            {
                return;
            }

            _store.Fingers.RemoveAt(index);
            try
            {
                TemplateStore.Save(_store);
                Log.Info("Fingerprint deleted; remaining fingers=" + _store.Fingers.Count + ".");
            }
            catch (Exception ex)
            {
                _store.Fingers.Insert(Math.Min(index, _store.Fingers.Count), finger);
                Log.Error("Fingerprint delete failed to save", ex);
                MacAlert.Inform(this, "Could not update the encrypted template file", ex.Message);
            }

            RefreshRows();
        }
    }
}
