using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Xml.Serialization;
using test_yolo.Controls;
using test_yolo.Models;
using test_yolo.Services;

namespace test_yolo
{
    public partial class Form1 : Form
    {
        private readonly BindingList<string> _classNames = new BindingList<string>();
        private readonly BindingList<AnnotationBox> _annotationBoxes = new BindingList<AnnotationBox>();
        private readonly BindingList<DetectionResult> _detectionResults = new BindingList<DetectionResult>();
        private readonly YoloAnnotationService _annotationService = new YoloAnnotationService();
        private readonly YoloCommandBuilder _commandBuilder = new YoloCommandBuilder();
        private readonly ProcessRunnerService _processRunner = new ProcessRunnerService();
        private readonly List<ImageListItem> _imageItems = new List<ImageListItem>();
        private readonly List<ImageListItem> _detectImageItems = new List<ImageListItem>();
        private readonly EnvironmentCheckService _environmentCheckService;

        private TabControl _tabMain;
        private TextBox _txtImageFolder;
        private ListBox _lstImages;
        private AnnotationCanvas _annotationCanvas;
        private ListBox _lstClasses;
        private TextBox _txtNewClassName;
        private ListBox _lstBoxes;
        private Label _lblImageStatus;
        private TextBox _txtDatasetOutput;

        private TextBox _txtPythonPath;
        private TextBox _txtTrainScript;
        private TextBox _txtDataYaml;
        private TextBox _txtModelPath;
        private NumericUpDown _numEpochs;
        private NumericUpDown _numImageSize;
        private NumericUpDown _numBatchSize;
        private TextBox _txtDevice;
        private TextBox _txtTrainOutput;
        private TextBox _txtRunName;
        private TextBox _txtTrainCommand;
        private TextBox _txtTrainLog;
        private TextBox _txtTrainEnvironment;

        private TextBox _txtDetectPython;
        private TextBox _txtDetectScript;
        private TextBox _txtDetectModel;
        private TextBox _txtDetectSource;
        private NumericUpDown _numConfidence;
        private TextBox _txtDetectOutput;
        private TextBox _txtDetectCommand;
        private TextBox _txtDetectLog;
        private TextBox _txtDetectEnvironment;
        private ListBox _lstDetectImages;
        private ListBox _lstDetectionResults;
        private PictureBox _picDetectPreview;
        private Label _lblDetectImageStatus;
        private Label _lblDetectResultSummary;
        private SplitContainer _detectTopSplit;
        private SplitContainer _detectMiddleSplit;
        private SplitContainer _detectBottomSplit;

        private string _currentImagePath;
        private string _currentDetectImagePath;
        private string _currentDetectOutputDirectory;
        private Image _currentAnnotationImage;
        private Image _currentDetectPreviewImage;
        private bool _isDetecting;
        private DetectionUiSettings _loadedDetectionSettings;
        private bool _detectSplitLayoutApplied;

        public Form1()
        {
            _environmentCheckService = new EnvironmentCheckService(_processRunner);
            InitializeComponent();
            InitializeUserInterface();
            InitializeBindings();
            InitializeDefaults();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            BeginInvoke(new Action(ApplyDetectionSplitLayout));
            BeginInvoke(new Action(async () => await RefreshEnvironmentStatusAsync(_txtPythonPath, _txtTrainEnvironment)));
            BeginInvoke(new Action(async () => await RefreshEnvironmentStatusAsync(_txtDetectPython, _txtDetectEnvironment)));
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            SaveDetectionPreferences();

            if (_currentAnnotationImage != null)
            {
                _currentAnnotationImage.Dispose();
                _currentAnnotationImage = null;
            }

            if (_currentDetectPreviewImage != null)
            {
                _currentDetectPreviewImage.Dispose();
                _currentDetectPreviewImage = null;
            }

            base.OnFormClosed(e);
        }

        private void InitializeUserInterface()
        {
            Text = "YOLO 目标检测工具";
            StartPosition = FormStartPosition.CenterScreen;
            WindowState = FormWindowState.Maximized;
            MinimumSize = new Size(1280, 780);

            _tabMain = new TabControl
            {
                Dock = DockStyle.Fill
            };

            _tabMain.TabPages.Add(CreateAnnotationTab());
            _tabMain.TabPages.Add(CreateTrainingTab());
            _tabMain.TabPages.Add(CreateDetectionTab());

            Controls.Add(_tabMain);
        }

        private void InitializeBindings()
        {
            _lstClasses.DataSource = _classNames;
            _lstBoxes.DataSource = _annotationBoxes;
            _lstDetectionResults.DataSource = _detectionResults;
            _annotationCanvas.BindBoxes(_annotationBoxes);
            _annotationCanvas.BoxesChanged += AnnotationCanvas_BoxesChanged;
            _annotationCanvas.SelectedBoxChanged += AnnotationCanvas_SelectedBoxChanged;
            _lstBoxes.SelectedIndexChanged += LstBoxes_SelectedIndexChanged;
            _lstClasses.SelectedIndexChanged += LstClasses_SelectedIndexChanged;
            _lstDetectionResults.SelectedIndexChanged += LstDetectionResults_SelectedIndexChanged;
        }

        private void InitializeDefaults()
        {
            _classNames.Add("object");
            _lstClasses.SelectedIndex = 0;

            var projectRoot = GetProjectRoot();
            var pythonScripts = Path.Combine(projectRoot, "PythonScripts");
            var preferredPythonPath = @"C:\Users\zhao.meng\Miniconda3\envs\py310\python.exe";
            _txtPythonPath.Text = File.Exists(preferredPythonPath) ? preferredPythonPath : "python";
            _txtTrainScript.Text = Path.Combine(pythonScripts, "train_yolo.py");
            _txtDataYaml.Text = Path.Combine(projectRoot, "dataset_export", "data.yaml");
            _txtDetectPython.Text = File.Exists(preferredPythonPath) ? preferredPythonPath : "python";
            _txtDetectScript.Text = Path.Combine(pythonScripts, "detect_yolo.py");
            _txtModelPath.Text = Path.Combine(projectRoot, "pretrained_models", "yolov8n.pt");
            _txtDetectModel.Text = Path.Combine(projectRoot, "pretrained_models", "yolov8n.pt");
            _txtTrainOutput.Text = Path.Combine(projectRoot, "runs", "train");
            _txtDetectOutput.Text = Path.Combine(projectRoot, "runs", "detect");
            _txtDatasetOutput.Text = Path.Combine(projectRoot, "dataset_export");
            _txtRunName.Text = "custom_object_train";
            UpdateCanvasCurrentClass();
            LoadDetectionPreferences();
        }

        private TabPage CreateAnnotationTab()
        {
            var page = new TabPage("标注");

            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3,
                Padding = new Padding(8)
            };
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            root.Controls.Add(CreateAnnotationToolbar(), 0, 0);
            root.Controls.Add(CreateAnnotationWorkspace(), 0, 1);
            root.Controls.Add(CreateAnnotationFooter(), 0, 2);

            page.Controls.Add(root);
            return page;
        }

        private Control CreateAnnotationToolbar()
        {
            var panel = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                WrapContents = true,
                FlowDirection = FlowDirection.LeftToRight,
                Padding = new Padding(0, 0, 0, 8)
            };

            panel.Controls.Add(CreateButton("打开图片文件夹", BtnOpenFolder_Click));
            panel.Controls.Add(_txtImageFolder = CreateTextBox(380, true));
            panel.Controls.Add(CreateButton("上一张", BtnPrev_Click));
            panel.Controls.Add(CreateButton("下一张", BtnNext_Click));
            panel.Controls.Add(CreateButton("保存当前标注", BtnSaveAnnotation_Click));
            panel.Controls.Add(CreateButton("删除选中框", BtnDeleteBox_Click));
            panel.Controls.Add(CreateButton("导出 YOLO 数据集", BtnExportDataset_Click));

            _lblImageStatus = new Label
            {
                AutoSize = true,
                Margin = new Padding(12, 9, 0, 0),
                Text = "未加载图片"
            };
            panel.Controls.Add(_lblImageStatus);
            return panel;
        }

        private Control CreateAnnotationWorkspace()
        {
            var split = new SplitContainer
            {
                Dock = DockStyle.Fill,
                SplitterDistance = 240,
                FixedPanel = FixedPanel.Panel1
            };

            _lstImages = new ListBox
            {
                Dock = DockStyle.Fill,
                IntegralHeight = false
            };
            _lstImages.SelectedIndexChanged += LstImages_SelectedIndexChanged;
            split.Panel1.Controls.Add(_lstImages);

            var rightSplit = new SplitContainer
            {
                Dock = DockStyle.Fill,
                SplitterDistance = 820,
                FixedPanel = FixedPanel.Panel2
            };

            _annotationCanvas = new AnnotationCanvas
            {
                Dock = DockStyle.Fill,
                Margin = new Padding(0)
            };
            rightSplit.Panel1.Controls.Add(_annotationCanvas);
            rightSplit.Panel2.Controls.Add(CreateAnnotationSidePanel());

            split.Panel2.Controls.Add(rightSplit);
            return split;
        }

        private Control CreateAnnotationSidePanel()
        {
            var panel = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 8,
                Padding = new Padding(8)
            };
            panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            panel.RowStyles.Add(new RowStyle(SizeType.Percent, 35F));
            panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            panel.RowStyles.Add(new RowStyle(SizeType.Percent, 35F));
            panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            panel.RowStyles.Add(new RowStyle(SizeType.Percent, 30F));

            panel.Controls.Add(CreateSectionLabel("新增类别"), 0, 0);

            var classInput = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                WrapContents = false
            };
            _txtNewClassName = CreateTextBox(150, false);
            classInput.Controls.Add(_txtNewClassName);
            classInput.Controls.Add(CreateButton("添加类别", BtnAddClass_Click));
            panel.Controls.Add(classInput, 0, 1);

            _lstClasses = new ListBox
            {
                Dock = DockStyle.Fill,
                IntegralHeight = false
            };
            panel.Controls.Add(_lstClasses, 0, 2);

            panel.Controls.Add(CreateSectionLabel("当前图片标注框"), 0, 3);
            _lstBoxes = new ListBox
            {
                Dock = DockStyle.Fill,
                IntegralHeight = false
            };
            panel.Controls.Add(_lstBoxes, 0, 4);

            panel.Controls.Add(CreateSectionLabel("导出目录"), 0, 5);
            _txtDatasetOutput = CreateTextBox(220, false);
            _txtDatasetOutput.Dock = DockStyle.Top;
            panel.Controls.Add(_txtDatasetOutput, 0, 6);

            panel.Controls.Add(new Label
            {
                Dock = DockStyle.Fill,
                Text = "操作说明：\r\n1. 先添加类别名并选中。\r\n2. 在图片上拖动鼠标框选目标。\r\n3. 一张图可有 0 到多个框。\r\n4. 保存后会生成同名 txt 标签。",
                Padding = new Padding(0, 8, 0, 0)
            }, 0, 7);

            return panel;
        }

        private Control CreateAnnotationFooter()
        {
            var panel = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                WrapContents = true,
                Padding = new Padding(0, 8, 0, 0)
            };

            panel.Controls.Add(new Label
            {
                AutoSize = true,
                Text = "提示：YOLO 标签为“类别ID 中心点X 中心点Y 宽度 高度”，程序会自动按归一化坐标保存。"
            });

            return panel;
        }

        private TabPage CreateTrainingTab()
        {
            var page = new TabPage("训练");
            var split = new SplitContainer
            {
                Dock = DockStyle.Fill,
                Orientation = Orientation.Horizontal,
                SplitterDistance = 360,
                Padding = new Padding(8)
            };

            split.Panel1.Controls.Add(CreateTrainingConfigPanel());
            split.Panel2.Controls.Add(CreateTrainingLogPanel());
            page.Controls.Add(split);
            return page;
        }

        private Control CreateTrainingConfigPanel()
        {
            var panel = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 3,
                RowCount = 10,
                AutoScroll = true
            };
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 120F));
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 110F));

            _txtPythonPath = CreateTextBox(0, false);
            _txtTrainScript = CreateTextBox(0, false);
            _txtDataYaml = CreateTextBox(0, false);
            _txtModelPath = CreateTextBox(0, false);
            _numEpochs = CreateNumeric(1, 10000, 100);
            _numImageSize = CreateNumeric(32, 4096, 640);
            _numBatchSize = CreateNumeric(1, 512, 8);
            _txtDevice = CreateTextBox(0, false);
            _txtTrainOutput = CreateTextBox(0, false);
            _txtRunName = CreateTextBox(0, false);
            _txtTrainCommand = CreateTextBox(0, true);
            _txtTrainCommand.Multiline = true;
            _txtTrainCommand.Height = 56;
            _txtTrainEnvironment = CreateTextBox(0, true);
            _txtTrainEnvironment.Multiline = true;
            _txtTrainEnvironment.Height = 68;
            _txtTrainEnvironment.ScrollBars = ScrollBars.Vertical;

            _txtDevice.Text = "cpu";

            AddRow(panel, 0, "Python", _txtPythonPath, CreateButton("选择", delegate { BrowseFileToTextBox(_txtPythonPath, "选择 Python", "可执行文件|*.exe|所有文件|*.*"); }));
            AddRow(panel, 1, "训练脚本", _txtTrainScript, CreateButton("选择", delegate { BrowseFileToTextBox(_txtTrainScript, "选择训练脚本", "Python 脚本|*.py|所有文件|*.*"); }));
            AddRow(panel, 2, "data.yaml", _txtDataYaml, CreateButton("选择", delegate { BrowseFileToTextBox(_txtDataYaml, "选择数据集配置", "YAML 文件|*.yaml;*.yml|所有文件|*.*"); }));
            AddRow(panel, 3, "预训练模型", _txtModelPath, CreateButton("选择", delegate { BrowseFileToTextBox(_txtModelPath, "选择模型", "PyTorch 模型|*.pt|所有文件|*.*"); }));
            AddRow(panel, 4, "Epochs", _numEpochs, null);
            AddRow(panel, 5, "图像尺寸", _numImageSize, null);
            AddRow(panel, 6, "Batch", _numBatchSize, null);
            AddRow(panel, 7, "Device", _txtDevice, null);
            AddRow(panel, 8, "输出目录", _txtTrainOutput, CreateButton("选择", delegate { BrowseFolderToTextBox(_txtTrainOutput); }));
            AddRow(panel, 9, "运行名称", _txtRunName, null);

            var outer = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 4
            };
            outer.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            outer.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            outer.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            outer.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            outer.Controls.Add(panel, 0, 0);

            var environmentPanel = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3,
                Padding = new Padding(0, 8, 0, 8)
            };
            environmentPanel.Controls.Add(CreateSectionLabel("训练环境检测"), 0, 0);
            environmentPanel.Controls.Add(_txtTrainEnvironment, 0, 1);
            environmentPanel.Controls.Add(CreateButton("检查训练环境", BtnCheckTrainEnvironment_Click), 0, 2);
            outer.Controls.Add(environmentPanel, 0, 1);

            var commandPanel = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                Padding = new Padding(0, 0, 0, 8)
            };
            commandPanel.Controls.Add(CreateSectionLabel("训练命令预览"), 0, 0);
            commandPanel.Controls.Add(_txtTrainCommand, 0, 1);
            outer.Controls.Add(commandPanel, 0, 2);

            var buttons = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                WrapContents = true
            };
            buttons.Controls.Add(CreateButton("生成训练命令", BtnGenerateTrainCommand_Click));
            buttons.Controls.Add(CreateButton("开始训练", BtnStartTraining_Click));
            outer.Controls.Add(buttons, 0, 3);
            return outer;
        }

        private Control CreateTrainingLogPanel()
        {
            var panel = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2
            };
            panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            panel.Controls.Add(CreateSectionLabel("训练日志"), 0, 0);
            _txtTrainLog = CreateTextBox(0, true);
            _txtTrainLog.Multiline = true;
            _txtTrainLog.ScrollBars = ScrollBars.Both;
            _txtTrainLog.Dock = DockStyle.Fill;
            panel.Controls.Add(_txtTrainLog, 0, 1);
            return panel;
        }

        private TabPage CreateDetectionTab()
        {
            var page = new TabPage("查找");
            var split = new SplitContainer
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(8)
            };
            split.Panel1.Controls.Add(CreateDetectionConfigPanel());
            split.Panel2.Controls.Add(CreateDetectionResultPanel());
            page.Controls.Add(split);
            return page;
        }

        private Control CreateDetectionConfigPanel()
        {
            var basicPanel = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 3,
                RowCount = 9,
                AutoScroll = true
            };
            basicPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 110F));
            basicPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            basicPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 100F));

            _txtDetectPython = CreateTextBox(0, false);
            _txtDetectScript = CreateTextBox(0, false);
            _txtDetectModel = CreateTextBox(0, false);
            _txtDetectSource = CreateTextBox(0, false);
            _numConfidence = new NumericUpDown
            {
                Dock = DockStyle.Fill,
                DecimalPlaces = 2,
                Minimum = 0.05M,
                Maximum = 1.00M,
                Increment = 0.05M,
                Value = 0.25M
            };
            _txtDetectOutput = CreateTextBox(0, false);
            _txtDetectCommand = CreateTextBox(0, true);
            _txtDetectCommand.Multiline = true;
            _txtDetectCommand.Height = 56;
            _txtDetectLog = CreateTextBox(0, true);
            _txtDetectLog.Multiline = true;
            _txtDetectLog.ScrollBars = ScrollBars.Both;
            _txtDetectLog.Dock = DockStyle.Fill;
            _txtDetectEnvironment = CreateTextBox(0, true);
            _txtDetectEnvironment.Multiline = true;
            _txtDetectEnvironment.Height = 68;
            _txtDetectEnvironment.ScrollBars = ScrollBars.Vertical;

            AddRow(basicPanel, 0, "Python", _txtDetectPython, CreateButton("选择", delegate { BrowseFileToTextBox(_txtDetectPython, "选择 Python", "可执行文件|*.exe|所有文件|*.*"); }));
            AddRow(basicPanel, 1, "检测脚本", _txtDetectScript, CreateButton("选择", delegate { BrowseFileToTextBox(_txtDetectScript, "选择检测脚本", "Python 脚本|*.py|所有文件|*.*"); }));
            AddRow(basicPanel, 2, "模型", _txtDetectModel, CreateButton("选择", delegate { BrowseFileToTextBox(_txtDetectModel, "选择模型", "PyTorch 模型|*.pt|所有文件|*.*"); }));
            AddRow(basicPanel, 3, "当前图片", _txtDetectSource, CreateButton("选图片", BtnBrowseDetectImage_Click));
            AddRow(basicPanel, 4, "置信度", _numConfidence, null);
            AddRow(basicPanel, 5, "输出目录", _txtDetectOutput, CreateButton("选择", delegate { BrowseFolderToTextBox(_txtDetectOutput); }));

            var detectFolderButtons = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                WrapContents = true
            };
            detectFolderButtons.Controls.Add(CreateButton("加载文件夹", BtnBrowseDetectFolder_Click));
            detectFolderButtons.Controls.Add(CreateButton("上一张", BtnDetectPrev_Click));
            detectFolderButtons.Controls.Add(CreateButton("下一张", BtnDetectNext_Click));
            basicPanel.Controls.Add(new Label
            {
                AutoSize = true,
                Text = "批量切换",
                Margin = new Padding(0, 8, 8, 0)
            }, 0, 6);
            basicPanel.Controls.Add(detectFolderButtons, 1, 6);
            basicPanel.SetColumnSpan(detectFolderButtons, 2);

            _lblDetectImageStatus = new Label
            {
                AutoSize = true,
                Text = "未加载检测图片",
                Margin = new Padding(0, 8, 0, 0)
            };
            basicPanel.Controls.Add(new Label
            {
                AutoSize = true,
                Text = "当前状态",
                Margin = new Padding(0, 8, 8, 0)
            }, 0, 7);
            basicPanel.Controls.Add(_lblDetectImageStatus, 1, 7);
            basicPanel.SetColumnSpan(_lblDetectImageStatus, 2);

            _lstDetectImages = new ListBox
            {
                Dock = DockStyle.Fill,
                Height = 120,
                IntegralHeight = false
            };
            _lstDetectImages.SelectedIndexChanged += LstDetectImages_SelectedIndexChanged;
            basicPanel.Controls.Add(new Label
            {
                AutoSize = true,
                Text = "图片列表",
                Margin = new Padding(0, 8, 8, 0)
            }, 0, 8);
            basicPanel.Controls.Add(_lstDetectImages, 1, 8);
            basicPanel.SetColumnSpan(_lstDetectImages, 2);

            var environmentPanel = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3,
                Padding = new Padding(0, 8, 0, 8)
            };
            environmentPanel.Controls.Add(CreateSectionLabel("检测环境检测"), 0, 0);
            environmentPanel.Controls.Add(_txtDetectEnvironment, 0, 1);
            environmentPanel.Controls.Add(CreateButton("检查检测环境", BtnCheckDetectEnvironment_Click), 0, 2);

            var commandPanel = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                Padding = new Padding(0, 0, 0, 8)
            };
            commandPanel.Controls.Add(CreateSectionLabel("检测命令预览"), 0, 0);
            commandPanel.Controls.Add(_txtDetectCommand, 0, 1);

            var logPanel = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2
            };
            logPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            logPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            logPanel.Controls.Add(CreateSectionLabel("检测日志"), 0, 0);
            logPanel.Controls.Add(_txtDetectLog, 0, 1);

            _detectBottomSplit = new SplitContainer
            {
                Dock = DockStyle.Fill,
                Orientation = Orientation.Horizontal,
                BorderStyle = BorderStyle.FixedSingle
            };
            _detectBottomSplit.Panel1.Controls.Add(commandPanel);
            _detectBottomSplit.Panel2.Controls.Add(logPanel);

            _detectMiddleSplit = new SplitContainer
            {
                Dock = DockStyle.Fill,
                Orientation = Orientation.Horizontal,
                BorderStyle = BorderStyle.FixedSingle
            };
            _detectMiddleSplit.Panel1.Controls.Add(environmentPanel);
            _detectMiddleSplit.Panel2.Controls.Add(_detectBottomSplit);

            _detectTopSplit = new SplitContainer
            {
                Dock = DockStyle.Fill,
                Orientation = Orientation.Horizontal,
                BorderStyle = BorderStyle.FixedSingle
            };
            _detectTopSplit.Panel1.Controls.Add(basicPanel);
            _detectTopSplit.Panel2.Controls.Add(_detectMiddleSplit);

            var outer = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2
            };
            outer.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            outer.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            outer.Controls.Add(_detectTopSplit, 0, 0);

            var buttons = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true
            };
            buttons.Controls.Add(CreateButton("生成检测命令", BtnGenerateDetectCommand_Click));
            buttons.Controls.Add(CreateButton("开始检测", BtnStartDetect_Click));
            outer.Controls.Add(buttons, 0, 1);
            return outer;
        }

        private Control CreateDetectionResultPanel()
        {
            var split = new SplitContainer
            {
                Dock = DockStyle.Fill,
                Orientation = Orientation.Horizontal
            };

            _picDetectPreview = new PictureBox
            {
                Dock = DockStyle.Fill,
                BackColor = Color.Black,
                SizeMode = PictureBoxSizeMode.Zoom
            };
            split.Panel1.Controls.Add(_picDetectPreview);

            var panel = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3
            };
            panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            panel.Controls.Add(CreateSectionLabel("检测结果"), 0, 0);
            _lblDetectResultSummary = new Label
            {
                AutoSize = true,
                Font = new Font(SystemFonts.DefaultFont, FontStyle.Bold),
                ForeColor = Color.DarkBlue,
                Text = "请先选择图片并开始检测。",
                Margin = new Padding(0, 0, 0, 6)
            };
            panel.Controls.Add(_lblDetectResultSummary, 0, 1);
            _lstDetectionResults = new ListBox
            {
                Dock = DockStyle.Fill,
                IntegralHeight = false,
                Font = new Font(SystemFonts.DefaultFont.FontFamily, 10F, FontStyle.Regular)
            };
            panel.Controls.Add(_lstDetectionResults, 0, 2);
            split.Panel2.Controls.Add(panel);
            return split;
        }

        private void BtnOpenFolder_Click(object sender, EventArgs e)
        {
            using (var dialog = new FolderBrowserDialog())
            {
                dialog.Description = "选择要标注的图片文件夹";
                if (dialog.ShowDialog(this) == DialogResult.OK)
                {
                    LoadImageFolder(dialog.SelectedPath);
                }
            }
        }

        private void LoadImageFolder(string folderPath)
        {
            _imageItems.Clear();
            _lstImages.Items.Clear();
            _txtImageFolder.Text = folderPath;

            LoadClassNames(folderPath);

            var supportedExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                ".jpg",
                ".jpeg",
                ".png",
                ".bmp"
            };

            var files = Directory.GetFiles(folderPath)
                .Where(path => supportedExtensions.Contains(Path.GetExtension(path)))
                .OrderBy(path => path)
                .ToList();

            foreach (var file in files)
            {
                var item = new ImageListItem(file);
                _imageItems.Add(item);
                _lstImages.Items.Add(item);
            }

            _lblImageStatus.Text = files.Count == 0 ? "当前目录没有图片" : string.Format(CultureInfo.InvariantCulture, "已加载 {0} 张图片", files.Count);

            if (_lstImages.Items.Count > 0)
            {
                _lstImages.SelectedIndex = 0;
            }
            else
            {
                ClearCurrentImage();
            }
        }

        private void LstImages_SelectedIndexChanged(object sender, EventArgs e)
        {
            var item = _lstImages.SelectedItem as ImageListItem;
            if (item != null)
            {
                LoadImageItem(item.Path);
            }
        }

        private void LoadImageItem(string imagePath)
        {
            _currentImagePath = imagePath;
            ReplaceCurrentAnnotationImage(Image.FromFile(imagePath));
            _annotationCanvas.SetImage(_currentAnnotationImage);
            LoadAnnotationBoxes(imagePath);
            UpdateImageStatus();
        }

        private void ReplaceCurrentAnnotationImage(Image image)
        {
            if (_currentAnnotationImage != null)
            {
                _currentAnnotationImage.Dispose();
            }

            _currentAnnotationImage = image;
        }

        private void LoadAnnotationBoxes(string imagePath)
        {
            _annotationBoxes.Clear();
            var loaded = _annotationService.LoadAnnotation(imagePath, _classNames.ToList());
            foreach (var box in loaded)
            {
                _annotationBoxes.Add(box);
            }
        }

        private void ClearCurrentImage()
        {
            _currentImagePath = null;
            _annotationBoxes.Clear();
            if (_currentAnnotationImage != null)
            {
                _currentAnnotationImage.Dispose();
                _currentAnnotationImage = null;
            }
            _annotationCanvas.SetImage(null);
        }

        private void UpdateImageStatus()
        {
            var currentIndex = _lstImages.SelectedIndex;
            var total = _lstImages.Items.Count;
            if (currentIndex >= 0 && total > 0)
            {
                _lblImageStatus.Text = string.Format(CultureInfo.InvariantCulture, "第 {0}/{1} 张：{2}", currentIndex + 1, total, Path.GetFileName(_currentImagePath));
            }
        }

        private void BtnPrev_Click(object sender, EventArgs e)
        {
            if (_lstImages.Items.Count == 0)
            {
                return;
            }

            _lstImages.SelectedIndex = Math.Max(0, _lstImages.SelectedIndex - 1);
        }

        private void BtnNext_Click(object sender, EventArgs e)
        {
            if (_lstImages.Items.Count == 0)
            {
                return;
            }

            _lstImages.SelectedIndex = Math.Min(_lstImages.Items.Count - 1, _lstImages.SelectedIndex + 1);
        }

        private void BtnAddClass_Click(object sender, EventArgs e)
        {
            var className = (_txtNewClassName.Text ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(className))
            {
                MessageBox.Show(this, "请输入类别名称。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            if (_classNames.Any(item => string.Equals(item, className, StringComparison.OrdinalIgnoreCase)))
            {
                MessageBox.Show(this, "该类别已存在。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            _classNames.Add(className);
            _lstClasses.SelectedIndex = _classNames.Count - 1;
            _txtNewClassName.Clear();
            SaveClassNamesIfPossible();
        }

        private void LstClasses_SelectedIndexChanged(object sender, EventArgs e)
        {
            UpdateCanvasCurrentClass();
        }

        private void UpdateCanvasCurrentClass()
        {
            var selectedName = _lstClasses.SelectedItem as string;
            if (string.IsNullOrWhiteSpace(selectedName))
            {
                return;
            }

            _annotationCanvas.CurrentClassId = _lstClasses.SelectedIndex;
            _annotationCanvas.CurrentLabel = selectedName;
        }

        private void BtnDeleteBox_Click(object sender, EventArgs e)
        {
            _annotationCanvas.DeleteSelectedBox();
        }

        private void AnnotationCanvas_BoxesChanged(object sender, EventArgs e)
        {
            _lstBoxes.Refresh();
        }

        private void AnnotationCanvas_SelectedBoxChanged(object sender, EventArgs e)
        {
            if (_annotationCanvas.SelectedBox != null)
            {
                _lstBoxes.SelectedItem = _annotationCanvas.SelectedBox;
            }
        }

        private void LstBoxes_SelectedIndexChanged(object sender, EventArgs e)
        {
            _annotationCanvas.SelectBox(_lstBoxes.SelectedItem as AnnotationBox);
        }

        private void BtnSaveAnnotation_Click(object sender, EventArgs e)
        {
            SaveCurrentAnnotation();
        }

        private void SaveCurrentAnnotation()
        {
            if (string.IsNullOrWhiteSpace(_currentImagePath))
            {
                MessageBox.Show(this, "请先选择图片。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            _annotationService.SaveAnnotation(_currentImagePath, _annotationBoxes);
            SaveClassNamesIfPossible();
            MessageBox.Show(this, "当前图片标注已保存。", "完成", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void BtnExportDataset_Click(object sender, EventArgs e)
        {
            if (_lstImages.Items.Count == 0)
            {
                MessageBox.Show(this, "请先加载图片。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            if (_classNames.Count == 0)
            {
                MessageBox.Show(this, "请至少添加一个类别。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            if (string.IsNullOrWhiteSpace(_txtDatasetOutput.Text))
            {
                using (var dialog = new FolderBrowserDialog())
                {
                    dialog.Description = "选择导出目录";
                    if (dialog.ShowDialog(this) == DialogResult.OK)
                    {
                        _txtDatasetOutput.Text = dialog.SelectedPath;
                    }
                }
            }

            if (string.IsNullOrWhiteSpace(_txtDatasetOutput.Text))
            {
                return;
            }

            try
            {
                SaveCurrentAnnotationSilently();
                var yamlPath = _annotationService.ExportDataset(_imageItems.Select(item => item.Path), _txtDatasetOutput.Text, _classNames.ToList());
                _txtDataYaml.Text = yamlPath;
                MessageBox.Show(this, "导出完成。\r\n" + yamlPath, "完成", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "导出失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void SaveCurrentAnnotationSilently()
        {
            if (!string.IsNullOrWhiteSpace(_currentImagePath))
            {
                _annotationService.SaveAnnotation(_currentImagePath, _annotationBoxes);
                SaveClassNamesIfPossible();
            }
        }

        private void LoadClassNames(string folderPath)
        {
            _classNames.Clear();
            var classFile = GetClassFilePath(folderPath);
            if (File.Exists(classFile))
            {
                foreach (var line in File.ReadAllLines(classFile, Encoding.UTF8))
                {
                    var name = line.Trim();
                    if (!string.IsNullOrWhiteSpace(name))
                    {
                        _classNames.Add(name);
                    }
                }
            }

            if (_classNames.Count == 0)
            {
                _classNames.Add("object");
            }

            _lstClasses.SelectedIndex = 0;
        }

        private void SaveClassNamesIfPossible()
        {
            if (string.IsNullOrWhiteSpace(_txtImageFolder.Text) || !Directory.Exists(_txtImageFolder.Text))
            {
                return;
            }

            File.WriteAllLines(GetClassFilePath(_txtImageFolder.Text), _classNames, Encoding.UTF8);
        }

        private static string GetClassFilePath(string folderPath)
        {
            return Path.Combine(folderPath, "classes.txt");
        }

        private void LoadDetectionPreferences()
        {
            try
            {
                var settingsPath = GetDetectionSettingsFilePath();
                if (!File.Exists(settingsPath))
                {
                    return;
                }

                var serializer = new XmlSerializer(typeof(DetectionUiSettings));
                using (var stream = File.OpenRead(settingsPath))
                {
                    var settings = serializer.Deserialize(stream) as DetectionUiSettings;
                    if (settings == null)
                    {
                        return;
                    }

                    if (!string.IsNullOrWhiteSpace(settings.DetectPythonPath))
                    {
                        _txtDetectPython.Text = settings.DetectPythonPath;
                    }

                    if (!string.IsNullOrWhiteSpace(settings.DetectScriptPath))
                    {
                        _txtDetectScript.Text = settings.DetectScriptPath;
                    }

                    if (!string.IsNullOrWhiteSpace(settings.DetectModelPath))
                    {
                        _txtDetectModel.Text = settings.DetectModelPath;
                    }

                    if (!string.IsNullOrWhiteSpace(settings.DetectOutputPath))
                    {
                        _txtDetectOutput.Text = settings.DetectOutputPath;
                    }

                    _loadedDetectionSettings = settings;

                    if (settings.Confidence >= _numConfidence.Minimum && settings.Confidence <= _numConfidence.Maximum)
                    {
                        _numConfidence.Value = settings.Confidence;
                    }

                    if (!string.IsNullOrWhiteSpace(settings.DetectFolderPath) && Directory.Exists(settings.DetectFolderPath))
                    {
                        LoadDetectImages(Directory.GetFiles(settings.DetectFolderPath)
                            .Where(IsSupportedImage)
                            .OrderBy(path => path)
                            .ToArray());

                        if (!string.IsNullOrWhiteSpace(settings.SelectedDetectImagePath))
                        {
                            SelectDetectImage(settings.SelectedDetectImagePath);
                        }
                    }
                    else if (!string.IsNullOrWhiteSpace(settings.SelectedDetectImagePath) && File.Exists(settings.SelectedDetectImagePath))
                    {
                        LoadDetectImages(new[] { settings.SelectedDetectImagePath });
                    }
                }
            }
            catch
            {
            }
        }

        private void SaveDetectionPreferences()
        {
            try
            {
                var settings = new DetectionUiSettings
                {
                    DetectPythonPath = _txtDetectPython != null ? _txtDetectPython.Text : string.Empty,
                    DetectScriptPath = _txtDetectScript != null ? _txtDetectScript.Text : string.Empty,
                    DetectModelPath = _txtDetectModel != null ? _txtDetectModel.Text : string.Empty,
                    DetectOutputPath = _txtDetectOutput != null ? _txtDetectOutput.Text : string.Empty,
                    SelectedDetectImagePath = _txtDetectSource != null ? _txtDetectSource.Text : string.Empty,
                    DetectFolderPath = GetCurrentDetectFolderPath(),
                    Confidence = _numConfidence != null ? _numConfidence.Value : 0.25M,
                    TopSplitterDistance = _detectTopSplit != null ? _detectTopSplit.SplitterDistance : 0,
                    MiddleSplitterDistance = _detectMiddleSplit != null ? _detectMiddleSplit.SplitterDistance : 0,
                    BottomSplitterDistance = _detectBottomSplit != null ? _detectBottomSplit.SplitterDistance : 0
                };

                var settingsPath = GetDetectionSettingsFilePath();
                Directory.CreateDirectory(Path.GetDirectoryName(settingsPath) ?? GetProjectRoot());

                var serializer = new XmlSerializer(typeof(DetectionUiSettings));
                using (var stream = File.Create(settingsPath))
                {
                    serializer.Serialize(stream, settings);
                }
            }
            catch
            {
            }
        }

        private void ApplySplitterDistance(SplitContainer splitContainer, int splitterDistance)
        {
            if (splitContainer == null || splitterDistance <= 0)
            {
                return;
            }

            var max = splitContainer.Orientation == Orientation.Horizontal
                ? splitContainer.Height - splitContainer.Panel2MinSize - splitContainer.SplitterWidth
                : splitContainer.Width - splitContainer.Panel2MinSize - splitContainer.SplitterWidth;
            var min = splitContainer.Panel1MinSize;

            if (max <= min)
            {
                return;
            }

            splitContainer.SplitterDistance = Math.Max(min, Math.Min(max, splitterDistance));
        }

        private void ApplyDetectionSplitLayout()
        {
            if (_detectTopSplit == null || _detectMiddleSplit == null || _detectBottomSplit == null)
            {
                return;
            }

            ConfigureSplitContainer(_detectTopSplit, 250, 260);
            ConfigureSplitContainer(_detectMiddleSplit, 120, 220);
            ConfigureSplitContainer(_detectBottomSplit, 100, 120);

            if (_loadedDetectionSettings != null)
            {
                ApplySplitterDistance(_detectTopSplit, _loadedDetectionSettings.TopSplitterDistance);
                ApplySplitterDistance(_detectMiddleSplit, _loadedDetectionSettings.MiddleSplitterDistance);
                ApplySplitterDistance(_detectBottomSplit, _loadedDetectionSettings.BottomSplitterDistance);
            }
            else if (!_detectSplitLayoutApplied)
            {
                ApplySplitterDistance(_detectTopSplit, 360);
                ApplySplitterDistance(_detectMiddleSplit, 150);
                ApplySplitterDistance(_detectBottomSplit, 130);
            }

            _detectSplitLayoutApplied = true;
        }

        private static void ConfigureSplitContainer(SplitContainer splitContainer, int requestedPanel1Min, int requestedPanel2Min)
        {
            if (splitContainer == null)
            {
                return;
            }

            var total = splitContainer.Orientation == Orientation.Horizontal ? splitContainer.Height : splitContainer.Width;
            if (total <= 0)
            {
                splitContainer.Panel1MinSize = 0;
                splitContainer.Panel2MinSize = 0;
                return;
            }

            var available = Math.Max(0, total - splitContainer.SplitterWidth);
            if (available <= 2)
            {
                splitContainer.Panel1MinSize = 0;
                splitContainer.Panel2MinSize = 0;
                return;
            }

            var panel1Min = Math.Min(requestedPanel1Min, Math.Max(0, available / 2 - 1));
            var panel2Min = Math.Min(requestedPanel2Min, Math.Max(0, available - panel1Min - 1));

            if (panel1Min + panel2Min >= available)
            {
                panel1Min = Math.Max(0, available / 2 - 1);
                panel2Min = Math.Max(0, available - panel1Min - 1);
            }

            splitContainer.Panel1MinSize = panel1Min;
            splitContainer.Panel2MinSize = panel2Min;
        }

        private string GetCurrentDetectFolderPath()
        {
            if (_detectImageItems.Count <= 1)
            {
                return string.Empty;
            }

            var folder = Path.GetDirectoryName(_detectImageItems[0].Path);
            if (string.IsNullOrWhiteSpace(folder))
            {
                return string.Empty;
            }

            return _detectImageItems.All(item => string.Equals(Path.GetDirectoryName(item.Path), folder, StringComparison.OrdinalIgnoreCase))
                ? folder
                : string.Empty;
        }

        private void SelectDetectImage(string imagePath)
        {
            for (var i = 0; i < _lstDetectImages.Items.Count; i++)
            {
                var item = _lstDetectImages.Items[i] as ImageListItem;
                if (item != null && string.Equals(item.Path, imagePath, StringComparison.OrdinalIgnoreCase))
                {
                    _lstDetectImages.SelectedIndex = i;
                    return;
                }
            }
        }

        private static string GetDetectionSettingsFilePath()
        {
            var basePath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "test_yolo");
            return Path.Combine(basePath, "detection-ui-settings.xml");
        }

        private async void BtnCheckTrainEnvironment_Click(object sender, EventArgs e)
        {
            await RefreshEnvironmentStatusAsync(_txtPythonPath, _txtTrainEnvironment);
        }

        private async void BtnCheckDetectEnvironment_Click(object sender, EventArgs e)
        {
            await RefreshEnvironmentStatusAsync(_txtDetectPython, _txtDetectEnvironment);
        }

        private async Task RefreshEnvironmentStatusAsync(TextBox pythonPathTextBox, TextBox targetTextBox)
        {
            if (targetTextBox == null || pythonPathTextBox == null)
            {
                return;
            }

            targetTextBox.Text = "正在检测 Python / pip / ultralytics ...";
            EnvironmentCheckResult result = null;

            try
            {
                result = await Task.Run(() => _environmentCheckService.Check(pythonPathTextBox.Text, GetProjectRoot()));
                ApplyResolvedPythonPath(pythonPathTextBox, result);
                targetTextBox.Text = result.ToDisplayText();
            }
            catch (Exception ex)
            {
                targetTextBox.Text = "环境检测失败：" + ex.Message;
            }
        }

        private void BtnGenerateTrainCommand_Click(object sender, EventArgs e)
        {
            try
            {
                var settings = CreateTrainingSettings();
                _txtTrainCommand.Text = _commandBuilder.BuildTrainingArguments(settings);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "训练参数错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private async void BtnStartTraining_Click(object sender, EventArgs e)
        {
            try
            {
                if (!await EnsureEnvironmentReadyAsync(_txtPythonPath.Text, _txtTrainEnvironment, "训练"))
                {
                    return;
                }

                var settings = CreateTrainingSettings();
                var arguments = _commandBuilder.BuildTrainingArguments(settings);
                _txtTrainCommand.Text = arguments;
                _txtTrainLog.Clear();
                AppendTrainLog("开始训练...");
                var exitCode = await _processRunner.RunAsync(settings.PythonPath, arguments, GetProjectRoot(), AppendTrainLog);
                AppendTrainLog("训练结束，退出码: " + exitCode.ToString(CultureInfo.InvariantCulture));
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "训练失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private async Task<bool> EnsureEnvironmentReadyAsync(string pythonPath, TextBox targetTextBox, string scenario)
        {
            var result = await Task.Run(() => _environmentCheckService.Check(pythonPath, GetProjectRoot()));
            targetTextBox.Text = result.ToDisplayText();
            ApplyResolvedPythonPath(scenario == "训练" ? _txtPythonPath : _txtDetectPython, result);
            if (!result.PythonAvailable || !result.UltralyticsAvailable)
            {
                var detail = new StringBuilder();
                detail.AppendLine(scenario + "环境未准备完成。");
                if (!string.IsNullOrWhiteSpace(result.ResolvedPythonPath))
                {
                    detail.AppendLine("当前建议 Python: " + result.ResolvedPythonPath);
                }
                if (!string.IsNullOrWhiteSpace(result.InstallCommand))
                {
                    detail.AppendLine("请先执行：");
                    detail.AppendLine(result.InstallCommand);
                }
                else
                {
                    detail.AppendLine("请先手动选择可用的 python.exe。");
                }

                MessageBox.Show(this, detail.ToString().TrimEnd(), "环境检查", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }

            return true;
        }

        private static void ApplyResolvedPythonPath(TextBox pythonPathTextBox, EnvironmentCheckResult result)
        {
            if (pythonPathTextBox == null || result == null || string.IsNullOrWhiteSpace(result.ResolvedPythonPath))
            {
                return;
            }

            if (result.UsedFallbackPython || string.IsNullOrWhiteSpace(pythonPathTextBox.Text) || string.Equals(pythonPathTextBox.Text.Trim(), "python", StringComparison.OrdinalIgnoreCase))
            {
                pythonPathTextBox.Text = result.ResolvedPythonPath;
            }
        }

        private TrainingSettings CreateTrainingSettings()
        {
            if (string.IsNullOrWhiteSpace(_txtPythonPath.Text))
            {
                throw new InvalidOperationException("请设置 Python 路径。");
            }

            if (string.IsNullOrWhiteSpace(_txtTrainScript.Text))
            {
                throw new InvalidOperationException("请设置训练脚本路径。");
            }

            if (string.IsNullOrWhiteSpace(_txtDataYaml.Text))
            {
                throw new InvalidOperationException("请先导出数据集或选择 data.yaml。");
            }

            if (string.IsNullOrWhiteSpace(_txtModelPath.Text))
            {
                throw new InvalidOperationException("请选择预训练模型文件。");
            }

            if (string.IsNullOrWhiteSpace(_txtTrainOutput.Text))
            {
                throw new InvalidOperationException("请设置训练输出目录。");
            }

            Directory.CreateDirectory(_txtTrainOutput.Text);

            return new TrainingSettings
            {
                PythonPath = _txtPythonPath.Text.Trim(),
                ScriptPath = _txtTrainScript.Text.Trim(),
                DataYamlPath = _txtDataYaml.Text.Trim(),
                ModelPath = _txtModelPath.Text.Trim(),
                Epochs = Decimal.ToInt32(_numEpochs.Value),
                ImageSize = Decimal.ToInt32(_numImageSize.Value),
                BatchSize = Decimal.ToInt32(_numBatchSize.Value),
                Device = string.IsNullOrWhiteSpace(_txtDevice.Text) ? "cpu" : _txtDevice.Text.Trim(),
                OutputDirectory = _txtTrainOutput.Text.Trim(),
                RunName = string.IsNullOrWhiteSpace(_txtRunName.Text) ? "custom_object_train" : _txtRunName.Text.Trim()
            };
        }

        private void AppendTrainLog(string message)
        {
            AppendTextThreadSafe(_txtTrainLog, message);
        }

        private void BtnBrowseDetectImage_Click(object sender, EventArgs e)
        {
            using (var dialog = new OpenFileDialog())
            {
                dialog.Title = "选择检测图片";
                dialog.Filter = "图片文件|*.jpg;*.jpeg;*.png;*.bmp|所有文件|*.*";
                if (dialog.ShowDialog(this) == DialogResult.OK)
                {
                    LoadDetectImages(new[] { dialog.FileName });
                }
            }
        }

        private void BtnBrowseDetectFolder_Click(object sender, EventArgs e)
        {
            using (var folder = new FolderBrowserDialog())
            {
                folder.Description = "选择包含待检测图片的目录";
                if (folder.ShowDialog(this) == DialogResult.OK)
                {
                    LoadDetectImages(Directory.GetFiles(folder.SelectedPath)
                        .Where(IsSupportedImage)
                        .OrderBy(path => path)
                        .ToArray());
                }
            }
        }

        private void LoadDetectImages(IEnumerable<string> imagePaths)
        {
            _detectImageItems.Clear();
            _lstDetectImages.Items.Clear();

            foreach (var path in imagePaths.Where(File.Exists))
            {
                var item = new ImageListItem(path);
                _detectImageItems.Add(item);
                _lstDetectImages.Items.Add(item);
            }

            if (_lstDetectImages.Items.Count == 0)
            {
                _txtDetectSource.Clear();
                _lblDetectImageStatus.Text = "当前没有可检测图片";
                UpdateDetectResultSummary(0, false);
                ClearDetectPreview();
                return;
            }

            _lstDetectImages.SelectedIndex = 0;
        }

        private async void LstDetectImages_SelectedIndexChanged(object sender, EventArgs e)
        {
            var item = _lstDetectImages.SelectedItem as ImageListItem;
            if (item == null)
            {
                return;
            }

            _currentDetectImagePath = item.Path;
            _txtDetectSource.Text = item.Path;
            _lblDetectImageStatus.Text = string.Format(CultureInfo.InvariantCulture, "第 {0}/{1} 张：{2}", _lstDetectImages.SelectedIndex + 1, _lstDetectImages.Items.Count, Path.GetFileName(item.Path));
            await StartDetectionForCurrentImageAsync(false);
        }

        private void BtnDetectPrev_Click(object sender, EventArgs e)
        {
            if (_lstDetectImages.Items.Count == 0)
            {
                return;
            }

            _lstDetectImages.SelectedIndex = Math.Max(0, _lstDetectImages.SelectedIndex - 1);
        }

        private void BtnDetectNext_Click(object sender, EventArgs e)
        {
            if (_lstDetectImages.Items.Count == 0)
            {
                return;
            }

            _lstDetectImages.SelectedIndex = Math.Min(_lstDetectImages.Items.Count - 1, _lstDetectImages.SelectedIndex + 1);
        }

        private void BtnGenerateDetectCommand_Click(object sender, EventArgs e)
        {
            try
            {
                _txtDetectCommand.Text = CreateDetectArguments();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "检测参数错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private async void BtnStartDetect_Click(object sender, EventArgs e)
        {
            await StartDetectionForCurrentImageAsync(false);
        }

        private async Task StartDetectionForCurrentImageAsync(bool preserveLog)
        {
            if (_isDetecting)
            {
                return;
            }

            try
            {
                _isDetecting = true;
                if (!await EnsureEnvironmentReadyAsync(_txtDetectPython.Text, _txtDetectEnvironment, "检测"))
                {
                    return;
                }

                var arguments = CreateDetectArguments();
                _txtDetectCommand.Text = arguments;
                if (!preserveLog)
                {
                    _txtDetectLog.Clear();
                }
                _detectionResults.Clear();
                _currentDetectOutputDirectory = null;
                ClearDetectPreview();
                AppendDetectLog("开始检测...");

                var exitCode = await _processRunner.RunAsync(_txtDetectPython.Text.Trim(), arguments, GetProjectRoot(), HandleDetectOutput);
                AppendDetectLog("检测结束，退出码: " + exitCode.ToString(CultureInfo.InvariantCulture));
                UpdateDetectResultSummary(_detectionResults.Count, true);
                ShowDetectPreviewForImage(_txtDetectSource.Text);
            }
            catch (Exception ex)
            {
                UpdateDetectResultSummary(0, false);
                MessageBox.Show(this, ex.Message, "检测失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                _isDetecting = false;
            }
        }

        private string CreateDetectArguments()
        {
            if (string.IsNullOrWhiteSpace(_txtDetectPython.Text))
            {
                throw new InvalidOperationException("请设置 Python 路径。");
            }

            if (string.IsNullOrWhiteSpace(_txtDetectScript.Text))
            {
                throw new InvalidOperationException("请设置检测脚本路径。");
            }

            if (string.IsNullOrWhiteSpace(_txtDetectModel.Text))
            {
                throw new InvalidOperationException("请选择检测模型文件。");
            }

            if (string.IsNullOrWhiteSpace(_txtDetectSource.Text))
            {
                throw new InvalidOperationException("请选择检测图片或目录。");
            }

            if (string.IsNullOrWhiteSpace(_txtDetectOutput.Text))
            {
                throw new InvalidOperationException("请设置检测输出目录。");
            }

            Directory.CreateDirectory(_txtDetectOutput.Text);
            return _commandBuilder.BuildDetectionArguments(_txtDetectScript.Text.Trim(), _txtDetectModel.Text.Trim(), _txtDetectSource.Text.Trim(), _numConfidence.Value, _txtDetectOutput.Text.Trim());
        }

        private void HandleDetectOutput(string message)
        {
            if (string.IsNullOrWhiteSpace(message))
            {
                return;
            }

            if (message.StartsWith("OUTPUT_DIR|", StringComparison.OrdinalIgnoreCase))
            {
                _currentDetectOutputDirectory = message.Substring("OUTPUT_DIR|".Length).Trim();
                AppendDetectLog(message);
                return;
            }

            if (message.StartsWith("DETECTION|", StringComparison.OrdinalIgnoreCase))
            {
                var parts = message.Split('|');
                if (parts.Length == 8)
                {
                    float confidence;
                    float x1;
                    float y1;
                    float x2;
                    float y2;
                    if (float.TryParse(parts[3], NumberStyles.Float, CultureInfo.InvariantCulture, out confidence) &&
                        float.TryParse(parts[4], NumberStyles.Float, CultureInfo.InvariantCulture, out x1) &&
                        float.TryParse(parts[5], NumberStyles.Float, CultureInfo.InvariantCulture, out y1) &&
                        float.TryParse(parts[6], NumberStyles.Float, CultureInfo.InvariantCulture, out x2) &&
                        float.TryParse(parts[7], NumberStyles.Float, CultureInfo.InvariantCulture, out y2))
                    {
                        var result = new DetectionResult
                        {
                            ImagePath = parts[1],
                            Label = parts[2],
                            Confidence = confidence,
                            BoundingBox = RectangleF.FromLTRB(x1, y1, x2, y2)
                        };
                        AddDetectionResult(result);
                        return;
                    }
                }
            }

            AppendDetectLog(message);
        }

        private void AddDetectionResult(DetectionResult result)
        {
            if (InvokeRequired)
            {
                BeginInvoke(new Action<DetectionResult>(AddDetectionResult), result);
                return;
            }

            _detectionResults.Add(result);
            UpdateDetectResultSummary(_detectionResults.Count, true);
            if (_detectionResults.Count == 1)
            {
                _lstDetectionResults.SelectedIndex = 0;
            }
        }

        private void AppendDetectLog(string message)
        {
            AppendTextThreadSafe(_txtDetectLog, message);
        }

        private void LstDetectionResults_SelectedIndexChanged(object sender, EventArgs e)
        {
            var result = _lstDetectionResults.SelectedItem as DetectionResult;
            if (result != null)
            {
                ShowDetectPreviewForImage(result.ImagePath);
            }
        }

        private void ShowDetectPreviewForImage(string imagePath)
        {
            if (!File.Exists(imagePath))
            {
                return;
            }

            var previewPath = ResolveDetectPreviewPath(imagePath);
            if (File.Exists(previewPath))
            {
                ReplaceDetectPreviewImage(LoadBitmapCopy(previewPath));
                return;
            }

            var related = _detectionResults.Where(item => string.Equals(item.ImagePath, imagePath, StringComparison.OrdinalIgnoreCase)).ToList();
            var bitmap = LoadBitmapCopy(imagePath);
            using (var graphics = Graphics.FromImage(bitmap))
            using (var pen = new Pen(Color.LimeGreen, 4F))
            using (var brush = new SolidBrush(Color.Yellow))
            using (var labelBackgroundBrush = new SolidBrush(Color.FromArgb(180, 0, 0, 0)))
            {
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                foreach (var item in related)
                {
                    graphics.DrawRectangle(pen, item.BoundingBox.X, item.BoundingBox.Y, item.BoundingBox.Width, item.BoundingBox.Height);
                    var labelText = string.Format(CultureInfo.InvariantCulture, "{0} {1:P0}", item.Label, item.Confidence);
                    var labelSize = graphics.MeasureString(labelText, Font);
                    var labelRect = new RectangleF(item.BoundingBox.X, Math.Max(0, item.BoundingBox.Y - labelSize.Height - 4F), labelSize.Width + 8F, labelSize.Height + 4F);
                    graphics.FillRectangle(labelBackgroundBrush, labelRect);
                    graphics.DrawString(labelText, Font, brush, labelRect.X + 4F, labelRect.Y + 2F);
                }
            }

            ReplaceDetectPreviewImage(bitmap);
        }

        private string ResolveDetectPreviewPath(string imagePath)
        {
            if (!string.IsNullOrWhiteSpace(_currentDetectOutputDirectory))
            {
                var candidate = Path.Combine(_currentDetectOutputDirectory, Path.GetFileName(imagePath));
                if (File.Exists(candidate))
                {
                    return candidate;
                }
            }

            return imagePath;
        }

        private void ReplaceDetectPreviewImage(Image image)
        {
            if (_currentDetectPreviewImage != null)
            {
                _currentDetectPreviewImage.Dispose();
            }

            _currentDetectPreviewImage = image;
            _picDetectPreview.Image = _currentDetectPreviewImage;
        }

        private void ClearDetectPreview()
        {
            _picDetectPreview.Image = null;
            if (_currentDetectPreviewImage != null)
            {
                _currentDetectPreviewImage.Dispose();
                _currentDetectPreviewImage = null;
            }
        }

        private void UpdateDetectResultSummary(int detectionCount, bool detectionCompleted)
        {
            if (_lblDetectResultSummary == null)
            {
                return;
            }

            if (!detectionCompleted)
            {
                _lblDetectResultSummary.Text = "请先选择图片并开始检测。";
                _lblDetectResultSummary.ForeColor = Color.DarkBlue;
                return;
            }

            if (detectionCount <= 0)
            {
                _lblDetectResultSummary.Text = "未检测到目标。可尝试降低置信度或更换 best.pt 模型。";
                _lblDetectResultSummary.ForeColor = Color.DarkRed;
                return;
            }

            _lblDetectResultSummary.Text = string.Format(CultureInfo.InvariantCulture, "共检测到 {0} 个目标。", detectionCount);
            _lblDetectResultSummary.ForeColor = Color.DarkGreen;
        }

        private static Bitmap LoadBitmapCopy(string imagePath)
        {
            using (var image = Image.FromFile(imagePath))
            {
                return new Bitmap(image);
            }
        }

        private static void AppendTextThreadSafe(TextBox textBox, string message)
        {
            if (textBox.InvokeRequired)
            {
                textBox.BeginInvoke(new Action<TextBox, string>(AppendTextThreadSafe), textBox, message);
                return;
            }

            textBox.AppendText(message + Environment.NewLine);
        }

        private static Button CreateButton(string text, EventHandler clickHandler)
        {
            var button = new Button
            {
                AutoSize = true,
                Text = text,
                Margin = new Padding(4)
            };
            if (clickHandler != null)
            {
                button.Click += clickHandler;
            }
            return button;
        }

        private static TextBox CreateTextBox(int width, bool readOnly)
        {
            var textBox = new TextBox
            {
                ReadOnly = readOnly,
                Margin = new Padding(4)
            };

            if (width > 0)
            {
                textBox.Width = width;
            }
            else
            {
                textBox.Dock = DockStyle.Fill;
            }

            return textBox;
        }

        private static NumericUpDown CreateNumeric(decimal min, decimal max, decimal value)
        {
            return new NumericUpDown
            {
                Dock = DockStyle.Fill,
                Minimum = min,
                Maximum = max,
                Value = value
            };
        }

        private static Label CreateSectionLabel(string text)
        {
            return new Label
            {
                AutoSize = true,
                Font = new Font(SystemFonts.DefaultFont, FontStyle.Bold),
                Margin = new Padding(0, 8, 0, 4),
                Text = text
            };
        }

        private static void AddRow(TableLayoutPanel panel, int rowIndex, string labelText, Control editor, Control button)
        {
            while (panel.RowCount <= rowIndex)
            {
                panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                panel.RowCount++;
            }

            panel.Controls.Add(new Label
            {
                AutoSize = true,
                Text = labelText,
                Margin = new Padding(0, 8, 8, 0)
            }, 0, rowIndex);
            panel.Controls.Add(editor, 1, rowIndex);
            if (button != null)
            {
                panel.Controls.Add(button, 2, rowIndex);
            }
        }

        private void BrowseFileToTextBox(TextBox textBox, string title, string filter)
        {
            using (var dialog = new OpenFileDialog())
            {
                dialog.Title = title;
                dialog.Filter = filter;
                if (dialog.ShowDialog(this) == DialogResult.OK)
                {
                    textBox.Text = dialog.FileName;
                }
            }
        }

        private void BrowseFolderToTextBox(TextBox textBox)
        {
            using (var dialog = new FolderBrowserDialog())
            {
                if (dialog.ShowDialog(this) == DialogResult.OK)
                {
                    textBox.Text = dialog.SelectedPath;
                }
            }
        }

        private static string GetProjectRoot()
        {
            var baseDirectory = AppDomain.CurrentDomain.BaseDirectory;
            return Path.GetFullPath(Path.Combine(baseDirectory, @"..\.."));
        }

        private static bool IsSupportedImage(string path)
        {
            var extension = Path.GetExtension(path);
            return string.Equals(extension, ".jpg", StringComparison.OrdinalIgnoreCase)
                || string.Equals(extension, ".jpeg", StringComparison.OrdinalIgnoreCase)
                || string.Equals(extension, ".png", StringComparison.OrdinalIgnoreCase)
                || string.Equals(extension, ".bmp", StringComparison.OrdinalIgnoreCase);
        }

        public class DetectionUiSettings
        {
            public string DetectPythonPath { get; set; }

            public string DetectScriptPath { get; set; }

            public string DetectModelPath { get; set; }

            public string DetectOutputPath { get; set; }

            public string DetectFolderPath { get; set; }

            public string SelectedDetectImagePath { get; set; }

            public decimal Confidence { get; set; }

            public int TopSplitterDistance { get; set; }

            public int MiddleSplitterDistance { get; set; }

            public int BottomSplitterDistance { get; set; }
        }

        private sealed class ImageListItem
        {
            public ImageListItem(string path)
            {
                Path = path;
            }

            public string Path { get; private set; }

            public override string ToString()
            {
                return System.IO.Path.GetFileName(Path);
            }
        }
    }
}
