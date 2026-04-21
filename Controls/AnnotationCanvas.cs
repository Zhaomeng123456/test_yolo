using System;
using System.ComponentModel;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using test_yolo.Models;

namespace test_yolo.Controls
{
    public class AnnotationCanvas : Control
    {
        private const int MinimumSelectionSize = 6;
        private readonly Pen _normalPen = new Pen(Color.LimeGreen, 2f);
        private readonly Pen _selectedPen = new Pen(Color.OrangeRed, 3f);
        private BindingList<AnnotationBox> _boxes = new BindingList<AnnotationBox>();
        private Image _currentImage;
        private Rectangle _imageBounds;
        private bool _isDrawing;
        private Point _dragStart;
        private Point _dragCurrent;
        private AnnotationBox _selectedBox;

        public AnnotationCanvas()
        {
            DoubleBuffered = true;
            BackColor = Color.FromArgb(30, 30, 30);
            CurrentLabel = "object";
        }

        public event EventHandler BoxesChanged;

        public event EventHandler SelectedBoxChanged;

        public Image CurrentImage
        {
            get { return _currentImage; }
        }

        public AnnotationBox SelectedBox
        {
            get { return _selectedBox; }
        }

        public int CurrentClassId { get; set; }

        public string CurrentLabel { get; set; }

        public void SetImage(Image image)
        {
            _currentImage = image;
            _selectedBox = null;
            Invalidate();
            OnSelectedBoxChanged();
        }

        public void BindBoxes(BindingList<AnnotationBox> boxes)
        {
            if (_boxes != null)
            {
                _boxes.ListChanged -= Boxes_ListChanged;
            }

            _boxes = boxes ?? new BindingList<AnnotationBox>();
            _boxes.ListChanged += Boxes_ListChanged;
            _selectedBox = null;
            Invalidate();
            OnSelectedBoxChanged();
        }

        public void SelectBox(AnnotationBox box)
        {
            _selectedBox = box;
            Invalidate();
            OnSelectedBoxChanged();
        }

        public void DeleteSelectedBox()
        {
            if (_selectedBox == null || _boxes == null)
            {
                return;
            }

            _boxes.Remove(_selectedBox);
            _selectedBox = null;
            Invalidate();
            OnBoxesChanged();
            OnSelectedBoxChanged();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            e.Graphics.Clear(BackColor);

            if (_currentImage == null)
            {
                using (var brush = new SolidBrush(Color.Gainsboro))
                {
                    var format = new StringFormat
                    {
                        Alignment = StringAlignment.Center,
                        LineAlignment = StringAlignment.Center
                    };
                    e.Graphics.DrawString("ÇëÏÈÑ¡ÔñÍ¼Æ¬", Font, brush, ClientRectangle, format);
                }
                return;
            }

            _imageBounds = CalculateImageBounds();
            e.Graphics.DrawImage(_currentImage, _imageBounds);

            foreach (var box in _boxes)
            {
                DrawBox(e.Graphics, box, box == _selectedBox);
            }

            if (_isDrawing)
            {
                using (var previewPen = new Pen(Color.DeepSkyBlue, 2f))
                {
                    previewPen.DashStyle = System.Drawing.Drawing2D.DashStyle.Dash;
                    e.Graphics.DrawRectangle(previewPen, NormalizeRectangle(_dragStart, _dragCurrent));
                }
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);

            if (_currentImage == null || !_imageBounds.Contains(e.Location) || e.Button != MouseButtons.Left)
            {
                return;
            }

            var hit = HitTest(e.Location);
            if (hit != null)
            {
                _selectedBox = hit;
                Invalidate();
                OnSelectedBoxChanged();
                return;
            }

            _isDrawing = true;
            _dragStart = ClampToImageBounds(e.Location);
            _dragCurrent = _dragStart;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);

            if (!_isDrawing)
            {
                return;
            }

            _dragCurrent = ClampToImageBounds(e.Location);
            Invalidate();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);

            if (!_isDrawing || _currentImage == null)
            {
                return;
            }

            _isDrawing = false;
            _dragCurrent = ClampToImageBounds(e.Location);
            var rect = NormalizeRectangle(_dragStart, _dragCurrent);
            if (rect.Width >= MinimumSelectionSize && rect.Height >= MinimumSelectionSize)
            {
                var pixelRect = ToImageRectangle(rect);
                var label = string.IsNullOrWhiteSpace(CurrentLabel) ? "object" : CurrentLabel.Trim();
                var box = AnnotationBox.FromPixelRectangle(pixelRect, _currentImage.Size, CurrentClassId, label);
                _boxes.Add(box);
                _selectedBox = box;
                OnBoxesChanged();
                OnSelectedBoxChanged();
            }

            Invalidate();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _normalPen.Dispose();
                _selectedPen.Dispose();
            }

            base.Dispose(disposing);
        }

        private void Boxes_ListChanged(object sender, ListChangedEventArgs e)
        {
            Invalidate();
        }

        private Rectangle CalculateImageBounds()
        {
            if (_currentImage == null || ClientSize.Width <= 0 || ClientSize.Height <= 0)
            {
                return Rectangle.Empty;
            }

            var ratioX = (float)ClientSize.Width / _currentImage.Width;
            var ratioY = (float)ClientSize.Height / _currentImage.Height;
            var ratio = Math.Min(ratioX, ratioY);
            var width = (int)(_currentImage.Width * ratio);
            var height = (int)(_currentImage.Height * ratio);
            var x = (ClientSize.Width - width) / 2;
            var y = (ClientSize.Height - height) / 2;
            return new Rectangle(x, y, width, height);
        }

        private void DrawBox(Graphics graphics, AnnotationBox box, bool selected)
        {
            var pixelRect = box.ToPixelRectangle(_currentImage.Size);
            var displayRect = ToDisplayRectangle(pixelRect);
            graphics.DrawRectangle(selected ? _selectedPen : _normalPen, displayRect.X, displayRect.Y, displayRect.Width, displayRect.Height);
            using (var brush = new SolidBrush(selected ? Color.OrangeRed : Color.LimeGreen))
            {
                graphics.DrawString(box.Label ?? "object", Font, brush, displayRect.X + 2, displayRect.Y + 2);
            }
        }

        private AnnotationBox HitTest(Point location)
        {
            return _boxes
                .Reverse()
                .FirstOrDefault(box => ToDisplayRectangle(box.ToPixelRectangle(_currentImage.Size)).Contains(location));
        }

        private Rectangle NormalizeRectangle(Point start, Point end)
        {
            var x = Math.Min(start.X, end.X);
            var y = Math.Min(start.Y, end.Y);
            var width = Math.Abs(start.X - end.X);
            var height = Math.Abs(start.Y - end.Y);
            return new Rectangle(x, y, width, height);
        }

        private Point ClampToImageBounds(Point point)
        {
            var x = Math.Max(_imageBounds.Left, Math.Min(_imageBounds.Right, point.X));
            var y = Math.Max(_imageBounds.Top, Math.Min(_imageBounds.Bottom, point.Y));
            return new Point(x, y);
        }

        private RectangleF ToImageRectangle(Rectangle displayRect)
        {
            var x = (displayRect.X - _imageBounds.X) / (float)_imageBounds.Width * _currentImage.Width;
            var y = (displayRect.Y - _imageBounds.Y) / (float)_imageBounds.Height * _currentImage.Height;
            var width = displayRect.Width / (float)_imageBounds.Width * _currentImage.Width;
            var height = displayRect.Height / (float)_imageBounds.Height * _currentImage.Height;
            return new RectangleF(x, y, width, height);
        }

        private Rectangle ToDisplayRectangle(RectangleF imageRect)
        {
            var x = _imageBounds.X + (imageRect.X / _currentImage.Width * _imageBounds.Width);
            var y = _imageBounds.Y + (imageRect.Y / _currentImage.Height * _imageBounds.Height);
            var width = imageRect.Width / _currentImage.Width * _imageBounds.Width;
            var height = imageRect.Height / _currentImage.Height * _imageBounds.Height;
            return Rectangle.Round(new RectangleF(x, y, width, height));
        }

        private void OnBoxesChanged()
        {
            if (BoxesChanged != null)
            {
                BoxesChanged(this, EventArgs.Empty);
            }
        }

        private void OnSelectedBoxChanged()
        {
            if (SelectedBoxChanged != null)
            {
                SelectedBoxChanged(this, EventArgs.Empty);
            }
        }
    }
}
