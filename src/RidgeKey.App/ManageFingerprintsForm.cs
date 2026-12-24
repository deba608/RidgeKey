using System;
using System.Drawing;
using System.Windows.Forms;
using RidgeKey.Core;

namespace RidgeKey.App
{
    /// <summary>Lists enrolled fingerprints and lets the user delete any of them.</summary>
    internal sealed class ManageFingerprintsForm : Form
    {
        private const int RowHeight = 68;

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
            UiTheme.StyleDialog(this);
            ClientSize = new Size(520, 404);
            KeyPreview = true;

            var title = new Label
            {
                Text = "Enrolled fingerprints",
                Font = UiTheme.Semibold(15f),
                ForeColor = UiTheme.TextPrimary,
                BackColor = Color.Transparent,
                AutoSize = false,
                Bounds = new Rectangle(28, 22, 464, 32)
            };
            Controls.Add(title);

            var subtitle = new Label
            {
                Text = "Up to " + TemplateStore.MaxFingers + " fingers can be enrolled. Delete one to replace it.",
                Font = UiTheme.Font(9.75f),
                ForeColor = UiTheme.TextMuted,
                BackColor = Color.Transparent,
                Bounds = new Rectangle(30, 56, 462, 22)
            };
            Controls.Add(subtitle);

            Controls.Add(UiTheme.Rule(28, 94, 464));

            _rowsPanel = new Panel
            {
                Bounds = new Rectangle(28, 95, 464, RowHeight * TemplateStore.MaxFingers),
                BackColor = UiTheme.Ground
            };
            Controls.Add(_rowsPanel);

            _emptyLabel = new Label
            {
                Text = "No fingerprints are enrolled yet.\r\nChoose Enroll Fingerprint… from the tray menu to add one.",
                Font = UiTheme.Font(10f),
                ForeColor = UiTheme.TextMuted,
                BackColor = UiTheme.Ground,
                TextAlign = ContentAlignment.MiddleCenter,
                Bounds = new Rectangle(28, 140, 464, 70),
                Visible = false
            };
            Controls.Add(_emptyLabel);
            _emptyLabel.BringToFront();

            Controls.Add(UiTheme.Rule(0, 336, 520));

            var closeButton = new SignButton
            {
                Text = "Close",
                Kind = SignButtonKind.Secondary,
                Bounds = new Rectangle(372, 352, 120, 36)
            };
            closeButton.Click += delegate { Close(); };
            Controls.Add(closeButton);
            CancelButton = closeButton;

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
                    Bounds = new Rectangle(0, y, _rowsPanel.Width, RowHeight),
                    BackColor = UiTheme.Ground
                };
                row.Paint += delegate(object sender, PaintEventArgs e)
                {
                    Graphics g = e.Graphics;
                    UiTheme.DrawEmblemRing(g, new RectangleF(0, (RowHeight - 40) / 2f, 40, 40), UiTheme.Accent, 0.6f);
                    using (var pen = new Pen(UiTheme.Hairline, 1f))
                    {
                        g.DrawLine(pen, 0, RowHeight - 1, row.Width, RowHeight - 1);
                    }
                };

                int samples = finger.Templates == null ? 0 : finger.Templates.Count;
                string created = finger.CreatedUtc == default(DateTime)
                    ? string.Empty
                    : "  ·  added " + finger.CreatedUtc.ToLocalTime().ToString("d MMM yyyy");

                var nameLabel = new Label
                {
                    Text = label,
                    Font = UiTheme.Semibold(11f),
                    ForeColor = UiTheme.TextPrimary,
                    BackColor = UiTheme.Ground,
                    Bounds = new Rectangle(56, 12, 280, 24)
                };
                row.Controls.Add(nameLabel);

                var detailLabel = new Label
                {
                    Text = samples + " encrypted template samples" + created,
                    Font = UiTheme.Font(9f),
                    ForeColor = UiTheme.TextMuted,
                    BackColor = UiTheme.Ground,
                    Bounds = new Rectangle(56, 36, 300, 20)
                };
                row.Controls.Add(detailLabel);

                var deleteButton = new SignButton
                {
                    Text = "Delete",
                    Kind = SignButtonKind.Danger,
                    AccessibleName = "Delete " + label,
                    Font = UiTheme.Semibold(9.5f),
                    Bounds = new Rectangle(row.Width - 92, (RowHeight - 32) / 2, 92, 32)
                };
                deleteButton.Click += delegate { DeleteFinger(captured); };
                row.Controls.Add(deleteButton);

                _rowsPanel.Controls.Add(row);
                y += RowHeight;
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
