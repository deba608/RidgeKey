using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using RidgeKey.Core;

namespace RidgeKey.App
{
    /// <summary>Lists enrolled fingerprints and lets the user delete any of them.</summary>
    internal sealed class ManageFingerprintsForm : Form
    {
        private readonly EnrollmentStore _store;
        private readonly Panel _rowsPanel;
        private readonly Label _emptyLabel;

        public ManageFingerprintsForm(EnrollmentStore store)
        {
            _store = store;

            Text = "RidgeKey — Manage Fingerprints";
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            TopMost = true;
            BackColor = UiTheme.BackgroundTop;
            ForeColor = UiTheme.TextPrimary;
            ClientSize = new Size(500, 390);

            var title = new Label
            {
                Text = "Enrolled fingerprints",
                Font = UiTheme.Font(16f, FontStyle.Bold),
                ForeColor = UiTheme.TextPrimary,
                BackColor = Color.Transparent,
                Bounds = new Rectangle(28, 20, 440, 34)
            };
            Controls.Add(title);

            var subtitle = new Label
            {
                Text = "Up to " + TemplateStore.MaxFingers + " fingers can be enrolled. Delete one to replace it.",
                Font = UiTheme.Font(9.5f),
                ForeColor = UiTheme.TextMuted,
                BackColor = Color.Transparent,
                Bounds = new Rectangle(28, 54, 440, 24)
            };
            Controls.Add(subtitle);

            _rowsPanel = new Panel
            {
                Bounds = new Rectangle(24, 86, 452, 222),
                BackColor = UiTheme.BackgroundTop
            };
            Controls.Add(_rowsPanel);

            _emptyLabel = new Label
            {
                Text = "No fingerprints are enrolled yet.",
                Font = UiTheme.Font(10.5f),
                ForeColor = UiTheme.TextMuted,
                BackColor = UiTheme.BackgroundTop,
                TextAlign = ContentAlignment.MiddleCenter,
                Bounds = new Rectangle(24, 140, 452, 60),
                Visible = false
            };
            Controls.Add(_emptyLabel);
            _emptyLabel.BringToFront();

            var closeButton = new PillButton
            {
                Text = "Close",
                Bounds = new Rectangle(180, 328, 140, 42),
                CanvasColor = UiTheme.BackgroundTop,
                FillColor = UiTheme.DeepNavy,
                HoverColor = Color.FromArgb(23, 42, 71),
                BorderColor = UiTheme.SurfaceBorder,
                TextColor = UiTheme.TextPrimary
            };
            closeButton.Click += delegate { Close(); };
            Controls.Add(closeButton);

            RefreshRows();
        }

        private void RefreshRows()
        {
            _rowsPanel.SuspendLayout();
            while (_rowsPanel.Controls.Count > 0)
            {
                Control old = _rowsPanel.Controls[0];
                _rowsPanel.Controls.Remove(old);
                old.Dispose();
            }

            bool any = _store.Fingers != null && _store.Fingers.Count > 0;
            _emptyLabel.Visible = !any;
            _rowsPanel.Visible = any;

            if (!any)
            {
                _rowsPanel.ResumeLayout();
                return;
            }

            int y = 0;
            var fingers = _store.Fingers.ToArray();
            foreach (StoredFinger finger in fingers)
            {
                string label = finger.Label;
                StoredFinger captured = finger;

                var row = new Panel
                {
                    Bounds = new Rectangle(0, y, _rowsPanel.Width, 62),
                    BackColor = UiTheme.Surface
                };
                row.Paint += delegate(object sender, PaintEventArgs e)
                {
                    e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                    using (GraphicsPath path = UiTheme.RoundedRect(new RectangleF(0.5f, 0.5f, row.Width - 1f, row.Height - 1f), 12f))
                    using (var pen = new Pen(UiTheme.SurfaceBorder, 1f))
                    {
                        e.Graphics.DrawPath(pen, path);
                    }
                };

                int samples = finger.Templates == null ? 0 : finger.Templates.Count;
                string created = finger.CreatedUtc == default(DateTime)
                    ? string.Empty
                    : "  •  added " + finger.CreatedUtc.ToLocalTime().ToString("d MMM yyyy");

                var nameLabel = new Label
                {
                    Text = label,
                    Font = UiTheme.Font(11f, FontStyle.Bold),
                    ForeColor = UiTheme.TextPrimary,
                    BackColor = UiTheme.Surface,
                    Bounds = new Rectangle(18, 9, 260, 24)
                };
                row.Controls.Add(nameLabel);

                var detailLabel = new Label
                {
                    Text = samples + " encrypted template samples" + created,
                    Font = UiTheme.Font(8.5f),
                    ForeColor = UiTheme.TextMuted,
                    BackColor = UiTheme.Surface,
                    Bounds = new Rectangle(18, 32, 300, 22)
                };
                row.Controls.Add(detailLabel);

                var deleteButton = new PillButton
                {
                    Text = "Delete",
                    Bounds = new Rectangle(row.Width - 110, 14, 90, 34),
                    CanvasColor = UiTheme.Surface,
                    FillColor = Color.FromArgb(48, 26, 36),
                    HoverColor = Color.FromArgb(74, 35, 48),
                    BorderColor = Color.FromArgb(150, 82, 82),
                    TextColor = Color.FromArgb(254, 202, 202),
                    CornerRadius = 17,
                    Font = UiTheme.Font(9.5f)
                };
                deleteButton.Click += delegate { DeleteFinger(captured); };
                row.Controls.Add(deleteButton);

                _rowsPanel.Controls.Add(row);
                y += 70;
            }

            _rowsPanel.ResumeLayout();
        }

        private void DeleteFinger(StoredFinger finger)
        {
            DialogResult answer = MessageBox.Show(
                this,
                "Delete \"" + finger.Label + "\"?\r\n\r\nYou will not be able to unlock with this fingerprint until you enroll it again.",
                "RidgeKey",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning,
                MessageBoxDefaultButton.Button2);
            if (answer != DialogResult.Yes)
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
                MessageBox.Show(
                    this,
                    "Could not update the encrypted template file.\r\n\r\n" + ex.Message,
                    "RidgeKey",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }

            RefreshRows();
        }
    }
}
