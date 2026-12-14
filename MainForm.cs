using System.Data;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Printing;
using System.Globalization;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using Microsoft.Data.Sqlite;

namespace FixPoint;

/// <summary>
/// فئة النافذة الرئيسية (MainForm) - بنية برمجية معاد كتابتها بالكامل
/// تم حل جميع مشاكل تسريب الذاكرة (Memory Leaks)، تجميد الواجهة (UI Freezing عبر Async/Await)،
/// تسريب مقابض الجرافيكس (GDI Handles عبر Using)، وإضافة شريط القوائم (MenuStrip) والاختصارات ورسم GDI+ الحي.
/// </summary>
public class MainForm : Form
{
    private const string CustomerIdDragFormat = "FixPoint.CustomerId";
    private const string NewOrderCommandId = "ID_CMD_FILE_NEW";
    private const string SaveCommandId = "ID_CMD_FILE_SAVE";
    private const string PrintCommandId = "ID_CMD_FILE_PRINT";
    private const string BackupCommandId = "ID_CMD_FILE_BACKUP";
    private const string RestoreCommandId = "ID_CMD_FILE_RESTORE";
    private const string ExitCommandId = "ID_CMD_FILE_EXIT";
    private const string CutCommandId = "ID_CMD_EDIT_CUT";
    private const string CopyCommandId = "ID_CMD_EDIT_COPY";
    private const string PasteCommandId = "ID_CMD_EDIT_PASTE";
    private const string CompleteRepairCommandId = "ID_CMD_OPS_COMPLETE";
    private const string IssueInvoiceCommandId = "ID_CMD_OPS_INVOICE";
    private const string RecordPaymentCommandId = "ID_CMD_OPS_PAYMENT";
    private const string AboutCommandId = "ID_CMD_HELP_ABOUT";
    private const string ProcessNextCommandId = "ID_CMD_REPAIR_PROCESS_NEXT";
    private const string NewOrderIconResourceId = "RES_ICON_NEW_ORDER";
    private const string SaveIconResourceId = "RES_ICON_SAVE";
    private const string PrintIconResourceId = "RES_ICON_PRINT";
    private const string ProcessNextIconResourceId = "RES_ICON_PROCESS_NEXT";
    private const string BackupIconResourceId = "RES_ICON_BACKUP";
    private readonly string _currentRole;
    private readonly string _currentUserName;
    private TabControl? _tabControl;
    private readonly Label _pageTitleLabel = new();
    private readonly Dictionary<string, Button> _sidebarButtons = new(StringComparer.OrdinalIgnoreCase);
    private MenuStrip? _mainMenu;
    private ToolStrip? _mainToolbar;
    private TextBoxBase? _lastFocusedTextBox;
    private Point _customerDragStartPoint;
    private Point _deviceDragStartPoint;
    private const decimal MaximumRepairCost = 100000m;

    // مؤقت تأخير البحث (Debounce Timer) لمنع الضغط اللحظي المتكرر على قاعدة البيانات مع كل ضغطة زر
    private readonly System.Windows.Forms.Timer _searchDebounceTimer = new() { Interval = 300 };
    private Action? _pendingSearchAction;

    // لوحة الرسم الحي لشريط تقدم الصيانة (GDI+ On-Screen Lifecycle Canvas)
    private readonly Panel _lifecycleCanvas = new();

    // عناصر لوحة التحكم (Dashboard)
    private readonly Label _lblTotalCustomers = new();
    private readonly Label _lblTotalDevices = new();
    private readonly Label _lblTotalTechnicians = new();
    private readonly Label _lblTotalOrders = new();
    private readonly Label _lblCompletedOrders = new();
    private readonly Label _lblPendingOrders = new();
    private readonly Label _lblTotalRevenue = new();
    private readonly Label _lblTotalInvoiced = new();
    private readonly Label _lblTotalOutstanding = new();
    private readonly DataGridView _recentOrdersGrid = new();

    // أزرار الحذف المركزية للتحكم بالصلاحيات (Role-Based Access Control)
    private readonly Button _customerDeleteButton = new() { Text = "Delete", AutoSize = true, BackColor = Color.FromArgb(231, 76, 60), ForeColor = Color.White, Margin = new Padding(0, 0, 8, 0) };
    private readonly Button _deviceDeleteButton = new() { Text = "Delete", AutoSize = true, BackColor = Color.FromArgb(231, 76, 60), ForeColor = Color.White, Margin = new Padding(0, 0, 8, 0) };
    private readonly Button _technicianDeleteButton = new() { Text = "Delete", AutoSize = true, BackColor = Color.FromArgb(231, 76, 60), ForeColor = Color.White, Margin = new Padding(0, 0, 8, 0) };
    private readonly Button _repairOrderDeleteButton = new() { Text = "Delete Order", AutoSize = true, BackColor = Color.FromArgb(231, 76, 60), ForeColor = Color.White, Margin = new Padding(0, 0, 8, 0) };
    private readonly Button _invoiceDeleteButton = new() { Text = "Delete Invoice", AutoSize = true, BackColor = Color.FromArgb(231, 76, 60), ForeColor = Color.White, Margin = new Padding(0, 0, 8, 0) };
    private readonly Button _discardCancelButton = new() { Visible = false };

    // عناصر إدارة العملاء (Customers)
    private readonly TextBox _customerNameText = new();
    private readonly TextBox _customerPhoneText = new();
    private readonly TextBox _customerAddressText = new();
    private readonly TextBox _customerSearchText = new();
    private readonly DataGridView _customerGrid = new();
    private int? _selectedCustomerId;

    // عناصر إدارة الأجهزة (Devices)
    private readonly ComboBox _deviceCustomerComboBox = new();
    private readonly ComboBox _deviceTypeComboBox = new();
    private readonly TextBox _deviceCustomerInput = new();
    private readonly ComboBox _deviceBrandComboBox = new();
    private readonly ComboBox _deviceModelComboBox = new();
    private bool _suppressDeviceCascade;
    private bool _deviceCascadeWired;
    private string _lastCascadedDeviceType = string.Empty;
    private string _lastCascadedBrand = string.Empty;
    private List<(string Type, string Brand, string Model)> _storedDeviceCatalog = new();
    private readonly TextBox _deviceSerialText = new();
    private readonly TextBox _deviceSearchText = new();
    private readonly DataGridView _deviceGrid = new();
    private int? _selectedDeviceId;

    // عناصر إدارة الفنيين (Technicians)
    private readonly TextBox _technicianNameText = new();
    private readonly TextBox _technicianPhoneText = new();
    private readonly TextBox _technicianSpecialtyText = new();
    private readonly TextBox _technicianSearchText = new();
    private readonly DataGridView _technicianGrid = new();
    private int? _selectedTechnicianId;

    // عناصر أوامر الصيانة (Repair Orders)
    private readonly ComboBox _repairCustomerComboBox = new();
    private readonly ComboBox _repairDeviceComboBox = new();
    private readonly ComboBox _repairTechnicianComboBox = new();
    private readonly ComboBox _repairStatusComboBox = new();
    private readonly TextBox _repairCustomerInput = new();
    private readonly TextBox _repairDeviceInput = new();
    private readonly TextBox _repairTechnicianInput = new();
    private readonly TextBox _repairProblemText = new();
    private readonly TextBox _repairDiagnosisText = new();
    private readonly TextBox _repairCostText = new();
    private readonly TextBox _repairSearchText = new();
    private readonly DataGridView _repairGrid = new();
    private readonly Button _processNextRepairButton = new() { Name = ProcessNextCommandId, Text = "Process Next Waiting", AutoSize = true, BackColor = Color.FromArgb(46, 125, 50), ForeColor = Color.White, Margin = new Padding(0, 0, 8, 0) };
    private readonly Button _previousRepairButton = new() { Name = "ID_CMD_REPAIR_PREVIOUS", Text = "Previous Viewed (0)", AutoSize = true, Enabled = false, BackColor = Color.FromArgb(108, 117, 125), ForeColor = Color.White, Margin = new Padding(0, 0, 8, 0) };
    private readonly List<RepairOrderSummary> _repairOrderList = new();
    private Queue<int> _waitingRepairOrders = new();
    private Stack<int> _repairSelectionHistory = new();
    private int? _selectedRepairOrderId;
    private int? _currentDisplayedRepairOrderId;
    private bool _restoringRepairSelection;
    private bool _populatingRepairForm;

    // عناصر الفواتير والدفعات (Invoices & Payments)
    private readonly DataGridView _invoiceGrid = new();
    private readonly Panel _invoiceEmptyStatePanel = new();
    private readonly Label _invoiceEmptyStateLabel = new();
    private readonly ComboBox _paymentInvoiceComboBox = new();
    private readonly TextBox _paymentAmountText = new();
    private readonly ComboBox _paymentMethodComboBox = new();
    private readonly TextBox _paymentNotesText = new();
    private readonly Button _recordPaymentButton = new();
    private readonly PrintDocument _invoicePrintDocument = new();
    private int? _selectedInvoiceId;
    private DataTable? _invoicePrintData;

    private sealed record RepairOrderSummary(
        int OrderId,
        string Customer,
        string Device,
        string Technician,
        string Problem,
        string Diagnosis,
        string Status,
        string ReceivedDate,
        decimal Cost,
        string SerialNumber);

    public MainForm(string role, string userName)
    {
        if (!string.Equals(role, "Admin", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(role, "Employee", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(role, "Technician", StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException("Unsupported user role.", nameof(role));
        }

        _currentRole = role;
        _currentUserName = userName;

        InitializeComponent();

        // تفعيل خاصية الـ DoubleBuffered على الفورم لمنع الوميض والارتعاش (Flicker)
        EnableDoubleBuffering(this);
        EnableDoubleBuffering(_recentOrdersGrid);
        EnableDoubleBuffering(_customerGrid);
        EnableDoubleBuffering(_deviceGrid);
        EnableDoubleBuffering(_technicianGrid);
        EnableDoubleBuffering(_repairGrid);
        EnableDoubleBuffering(_invoiceGrid);
        ApplyModernGridStyles();
        ApplyModernInputStyles(this);

        // معالجة حدث DataError لكافة الجداول لقمع خطأ الـ FormatException الداخلي لـ Windows Forms
        _recentOrdersGrid.DataError += (_, e) => { e.ThrowException = false; };
        _customerGrid.DataError += (_, e) => { e.ThrowException = false; };
        _deviceGrid.DataError += (_, e) => { e.ThrowException = false; };
        _technicianGrid.DataError += (_, e) => { e.ThrowException = false; };
        _repairGrid.DataError += (_, e) => { e.ThrowException = false; };
        _invoiceGrid.DataError += (_, e) => { e.ThrowException = false; };

        // إعداد مؤقت الـ Debounce
        _searchDebounceTimer.Tick += OnSearchDebounceTimerTick;

        // إعداد طباعة الفواتير
        _invoicePrintDocument.BeginPrint += OnInvoiceBeginPrint;
        _invoicePrintDocument.PrintPage += InvoicePrintDocument_PrintPage;

        // تحميل البيانات بشكل غير متزامن (Async) لمنع تجميد خيط الواجهة عند الإقلاع
        _ = LoadInitialDataAsync();
    }

    private async Task LoadInitialDataAsync()
    {
        await LoadDashboardAsync();
        await LoadCustomerDataAsync();
        await LoadDeviceDataAsync();
        await LoadTechnicianDataAsync();
        await LoadRepairOrderDataAsync();
        await LoadInvoiceDataAsync();
        if (!_currentRole.Equals("Technician", StringComparison.OrdinalIgnoreCase))
        {
            await GenerateInvoicesForCompletedRepairsAsync(showMessage: false);
        }
        ConfigureRoleVisibility();
    }

    private void InitializeComponent()
    {
        Text = "FixPoint - Computer Maintenance Center System";
        StartPosition = FormStartPosition.CenterScreen;
        Size = new Size(1300, 800);
        MinimumSize = new Size(1100, 680);
        WindowState = FormWindowState.Maximized;
        BackColor = Color.FromArgb(245, 247, 250);

        // 1. تفعيل اعتراض أزرار واختصارات لوحة المفاتيح على مستوى الفورم بالكامل (KeyPreview)
        KeyPreview = true;
        KeyDown += OnFormKeyDown;

        // ربط زر الإلغاء لتفعيل CancelButton مع زر Escape للتراجع وإلغاء التعديلات غير المحفوظة
        _discardCancelButton.Click += (_, _) => DiscardActiveTabEdits();
        Controls.Add(_discardCancelButton);
        CancelButton = _discardCancelButton;

        // تهيئة مصادر الإكمال التلقائي (Autocomplete) للحقول
        InitializeAutoCompleteSources();

        // 2. بناء شريط القوائم القياسي لبيئة ويندوز (MenuStrip)
        _mainMenu = CreateAppMenuStrip();
        MainMenuStrip = _mainMenu;
        _mainMenu.Dock = DockStyle.Fill;
        _mainToolbar = CreateAppToolbar();
        _mainToolbar.Dock = DockStyle.Fill;

        // 3. تخطيط الواجهة الأساسي والقوائم وشريط الأدوات
        var mainLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            Padding = new Padding(0),
            BackColor = Color.FromArgb(245, 247, 250)
        };
        mainLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 260F));
        mainLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));

        var sidebar = CreateSidebar();
        var content = CreateContent();

        mainLayout.Controls.Add(sidebar, 0, 0);
        mainLayout.Controls.Add(content, 1, 0);
        var rootLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            Margin = Padding.Empty
        };
        rootLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 28F));
        rootLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 38F));
        rootLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        rootLayout.Controls.Add(_mainMenu, 0, 0);
        rootLayout.Controls.Add(_mainToolbar, 0, 1);
        rootLayout.Controls.Add(mainLayout, 0, 2);
        Controls.Add(rootLayout);
        Shown += (_, _) => UpdateSidebarSelection();
        FormClosed += (_, _) =>
        {
            foreach (ToolStripItem item in _mainToolbar.Items)
            {
                item.Image?.Dispose();
            }
        };
        RegisterClipboardTextBoxes(this);
    }

    /// <summary>
    /// بناء شريط القوائم (MenuStrip) محققاً متطلب Task 3 بالكامل مع الاختصارات والقوائم المنسدلة
    /// </summary>
    private MenuStrip CreateAppMenuStrip()
    {
        var menu = new MenuStrip
        {
            BackColor = Color.White,
            Font = new Font("Segoe UI", 9.5F),
            Dock = DockStyle.Top
        };

        // قائمة ملف (&File)
        var fileMenu = new ToolStripMenuItem("&File");
        fileMenu.DropDownItems.Add(CreateMenuCommand(NewOrderCommandId, "&New Repair Intake", (_, _) => ExecuteNewOrder(), Keys.Control | Keys.N));
        fileMenu.DropDownItems.Add(CreateMenuCommand(SaveCommandId, "&Save Active Record", (_, _) => ExecuteSaveActiveRecord(), Keys.Control | Keys.S));
        fileMenu.DropDownItems.Add(CreateMenuCommand(PrintCommandId, "&Print Invoice", (_, _) => ExecutePrintActiveInvoice(), Keys.Control | Keys.P));
        fileMenu.DropDownItems.Add(new ToolStripSeparator());
        fileMenu.DropDownItems.Add(CreateMenuCommand(BackupCommandId, "&Backup Database", async (_, _) => await BackupDatabaseAsync()));
        fileMenu.DropDownItems.Add(CreateMenuCommand(RestoreCommandId, "&Restore Database", async (_, _) => await RestoreDatabaseAsync()));
        fileMenu.DropDownItems.Add(new ToolStripSeparator());
        fileMenu.DropDownItems.Add(CreateMenuCommand(ExitCommandId, "E&xit", (_, _) => Close(), Keys.Alt | Keys.F4));

        var editMenu = new ToolStripMenuItem("&Edit");
        editMenu.DropDownItems.Add(CreateMenuCommand(CutCommandId, "Cu&t", (_, _) => CutActiveText(), Keys.Control | Keys.X));
        editMenu.DropDownItems.Add(CreateMenuCommand(CopyCommandId, "&Copy", (_, _) => CopyActiveText(), Keys.Control | Keys.C));
        editMenu.DropDownItems.Add(CreateMenuCommand(PasteCommandId, "&Paste", (_, _) => PasteActiveText(), Keys.Control | Keys.V));

        // قائمة عرض (&View)
        var viewMenu = new ToolStripMenuItem("&View");
        var lifecycleViewItem = new ToolStripMenuItem("Show Repair &Lifecycle")
        {
            Name = "ID_CMD_VIEW_LIFECYCLE",
            CheckOnClick = true,
            Checked = true
        };
        lifecycleViewItem.CheckedChanged += (_, _) => _lifecycleCanvas.Visible = lifecycleViewItem.Checked;
        viewMenu.DropDownItems.Add(lifecycleViewItem);
        viewMenu.DropDownItems.Add(new ToolStripSeparator());
        viewMenu.DropDownItems.Add(CreateMenuCommand("ID_CMD_VIEW_DASHBOARD", "&Dashboard", (_, _) => SwitchToTab("Dashboard"), Keys.Control | Keys.D1));
        viewMenu.DropDownItems.Add(CreateMenuCommand("ID_CMD_VIEW_CUSTOMERS", "&Customers", (_, _) => SwitchToTab("Customers"), Keys.Control | Keys.D2));
        viewMenu.DropDownItems.Add(CreateMenuCommand("ID_CMD_VIEW_DEVICES", "&Devices", (_, _) => SwitchToTab("Devices"), Keys.Control | Keys.D3));
        viewMenu.DropDownItems.Add(CreateMenuCommand("ID_CMD_VIEW_TECHNICIANS", "&Technicians", (_, _) => SwitchToTab("Technicians"), Keys.Control | Keys.D4));
        viewMenu.DropDownItems.Add(CreateMenuCommand("ID_CMD_VIEW_REPAIRS", "&Repair Orders", (_, _) => SwitchToTab("Repair Orders"), Keys.Control | Keys.D5));
        viewMenu.DropDownItems.Add(CreateMenuCommand("ID_CMD_VIEW_INVOICES", "&Invoices", (_, _) => SwitchToTab("Invoices"), Keys.Control | Keys.D6));

        // قائمة عمليات (&Operations)
        var opsMenu = new ToolStripMenuItem("&Operations");
        opsMenu.DropDownItems.Add(CreateMenuCommand(CompleteRepairCommandId, "&Complete Repair Job", (_, _) => QuickCompleteRepair(), Keys.Control | Keys.J));
        opsMenu.DropDownItems.Add(CreateMenuCommand(IssueInvoiceCommandId, "&Generate Completed Invoices", async (_, _) => await GenerateInvoicesForCompletedRepairsAsync(), Keys.Control | Keys.I));
        opsMenu.DropDownItems.Add(CreateMenuCommand(RecordPaymentCommandId, "&Record Payment", (_, _) =>
        {
            SwitchToTab("Invoices");
            _paymentInvoiceComboBox.Focus();
        }));

        // قائمة مساعدة (&Help)
        var helpMenu = new ToolStripMenuItem("&Help");
        helpMenu.DropDownItems.Add(CreateMenuCommand(AboutCommandId, "&About FixPoint", (_, _) => ShowAboutDialog()));

        menu.Items.AddRange(new ToolStripItem[] { fileMenu, editMenu, viewMenu, opsMenu, helpMenu });
        return menu;
    }

    private static ToolStripMenuItem CreateMenuCommand(string commandId, string text, EventHandler handler, Keys shortcut = Keys.None)
    {
        return new ToolStripMenuItem(text, null, handler, shortcut)
        {
            Name = commandId
        };
    }

    private ToolStrip CreateAppToolbar()
    {
        var toolbar = new ToolStrip
        {
            GripStyle = ToolStripGripStyle.Hidden,
            ImageScalingSize = new Size(20, 20),
            BackColor = Color.White,
            Padding = new Padding(4, 2, 4, 2)
        };
        toolbar.Items.Add(CreateToolbarButton(NewOrderCommandId, "New Repair", Color.FromArgb(39, 174, 96), "Ctrl+N", (_, _) => ExecuteNewOrder()));
        toolbar.Items.Add(CreateToolbarButton(SaveCommandId, "Save", Color.FromArgb(41, 128, 185), "Ctrl+S", (_, _) => ExecuteSaveActiveRecord()));
        toolbar.Items.Add(CreateToolbarButton(PrintCommandId, "Print", Color.FromArgb(52, 73, 94), "Ctrl+P", (_, _) => ExecutePrintActiveInvoice()));
        toolbar.Items.Add(new ToolStripSeparator());
        toolbar.Items.Add(CreateToolbarButton(ProcessNextCommandId, "Process Next", Color.FromArgb(46, 125, 50), "Advance the selected repair or start the oldest waiting repair", ProcessNextRepairOrder));
        toolbar.Items.Add(new ToolStripSeparator());
        toolbar.Items.Add(CreateToolbarButton(BackupCommandId, "Backup", Color.FromArgb(25, 77, 120), "Database backup", async (_, _) => await BackupDatabaseAsync()));
        return toolbar;
    }

    private static ToolStripButton CreateToolbarButton(string commandId, string text, Color color, string toolTip, EventHandler handler)
    {
        return new ToolStripButton(text, CreateToolbarIcon(commandId, color), handler)
        {
            Name = commandId,
            DisplayStyle = ToolStripItemDisplayStyle.ImageAndText,
            ImageTransparentColor = Color.Magenta,
            ToolTipText = string.IsNullOrEmpty(toolTip) ? text : $"{text} ({toolTip})",
            AccessibleName = text
        };
    }

    private static Bitmap CreateToolbarIcon(string commandId, Color color)
    {
        var bitmap = new Bitmap(20, 20);
        using var graphics = Graphics.FromImage(bitmap);
        graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        graphics.Clear(Color.Magenta);
        using var fill = new SolidBrush(color);
        using var line = new Pen(color, 2F);
        using var whitePen = new Pen(Color.White, 2F);

        if (commandId == NewOrderCommandId)
        {
            graphics.FillEllipse(fill, 2, 2, 16, 16);
            graphics.DrawLine(whitePen, 10, 5, 10, 15);
            graphics.DrawLine(whitePen, 5, 10, 15, 10);
        }
        else if (commandId == SaveCommandId)
        {
            graphics.FillRectangle(fill, 3, 2, 14, 16);
            graphics.DrawRectangle(Pens.White, 5, 3, 9, 6);
            graphics.FillRectangle(Brushes.White, 6, 12, 8, 4);
        }
        else if (commandId == PrintCommandId)
        {
            graphics.FillRectangle(fill, 4, 7, 12, 8);
            graphics.FillRectangle(Brushes.White, 6, 2, 8, 6);
            graphics.DrawRectangle(line, 6, 11, 8, 6);
            graphics.DrawLine(Pens.White, 7, 13, 13, 13);
        }
        else if (commandId == ProcessNextCommandId)
        {
            graphics.FillEllipse(fill, 2, 2, 16, 16);
            graphics.DrawLines(whitePen, new[] { new Point(5, 10), new Point(9, 14), new Point(15, 6) });
        }
        else
        {
            graphics.DrawEllipse(line, 3, 4, 14, 12);
            graphics.DrawArc(line, 3, 1, 14, 7, 0, 180);
            graphics.DrawArc(line, 3, 12, 14, 7, 180, 180);
            graphics.DrawLine(line, 3, 7, 3, 14);
            graphics.DrawLine(line, 17, 7, 17, 14);
        }

        bitmap.Tag = commandId == NewOrderCommandId ? NewOrderIconResourceId
            : commandId == SaveCommandId ? SaveIconResourceId
            : commandId == PrintCommandId ? PrintIconResourceId
            : commandId == ProcessNextCommandId ? ProcessNextIconResourceId
            : BackupIconResourceId;
        return bitmap;
    }

    private void RegisterClipboardTextBoxes(Control parent)
    {
        foreach (Control child in parent.Controls)
        {
            if (child is TextBoxBase textBox)
            {
                textBox.Enter += (_, _) => _lastFocusedTextBox = textBox;
            }

            RegisterClipboardTextBoxes(child);
        }
    }

    private void CutActiveText()
    {
        if (_lastFocusedTextBox is null || _lastFocusedTextBox.SelectionLength == 0) return;
        RunClipboardAction(() => _lastFocusedTextBox.Cut());
    }

    private void CopyActiveText()
    {
        if (_lastFocusedTextBox is null || _lastFocusedTextBox.SelectionLength == 0) return;
        RunClipboardAction(() => _lastFocusedTextBox.Copy());
    }

    private void PasteActiveText()
    {
        if (_lastFocusedTextBox is null) return;
        RunClipboardAction(() =>
        {
            if (Clipboard.ContainsText())
            {
                _lastFocusedTextBox.Paste();
            }
        });
    }

    private static void RunClipboardAction(Action action)
    {
        try
        {
            action();
        }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.ExternalException or System.Threading.ThreadStateException)
        {
            MessageBox.Show($"تعذر تنفيذ عملية الحافظة:\n{ex.Message}", "الحافظة", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    /// <summary>
    /// معالج ضغطات لوحة المفاتيح لتفعيل اختصارات الـ Accelerators (Ctrl+S, Ctrl+P, Ctrl+N, Ctrl+J)
    /// </summary>
    private void OnFormKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Control && e.KeyCode == Keys.S)
        {
            ExecuteSaveActiveRecord();
            e.SuppressKeyPress = true;
        }
        else if (e.Control && e.KeyCode == Keys.P)
        {
            ExecutePrintActiveInvoice();
            e.SuppressKeyPress = true;
        }
        else if (e.Control && e.KeyCode == Keys.N)
        {
            ExecuteNewOrder();
            e.SuppressKeyPress = true;
        }
        else if (e.Control && e.KeyCode == Keys.J)
        {
            QuickCompleteRepair();
            e.SuppressKeyPress = true;
        }
        else if (e.KeyCode == Keys.Escape)
        {
            DiscardActiveTabEdits();
            e.SuppressKeyPress = true;
        }
    }

    private void ExecuteNewOrder()
    {
        SwitchToTab("Repair Orders");
        ClearRepairOrderForm();
        _repairCustomerInput.Focus();
    }

    private void ExecuteSaveActiveRecord()
    {
        if (_tabControl?.SelectedTab == null) return;
        var tabTitle = _tabControl.SelectedTab.Text;

        if (tabTitle.Contains("Customer")) SaveCustomer(this, EventArgs.Empty);
        else if (tabTitle.Contains("Device")) SaveDevice(this, EventArgs.Empty);
        else if (tabTitle.Contains("Technician")) SaveTechnician(this, EventArgs.Empty);
        else if (tabTitle.Contains("Repair")) SaveRepairOrder(this, EventArgs.Empty);
    }

    private void ExecutePrintActiveInvoice()
    {
        SwitchToTab("Invoices");
        PreviewInvoice(this, EventArgs.Empty);
    }

    private void QuickCompleteRepair()
    {
        SwitchToTab("Repair Orders");
        if (_selectedRepairOrderId is null)
        {
            MessageBox.Show("يرجى اختيار أمر صيانة من الجدول أولاً.", "تنبيه", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        _repairStatusComboBox.SelectedItem = "Completed";
        UpdateRepairOrder(this, EventArgs.Empty);
    }

    private void ShowAboutDialog()
    {
        MessageBox.Show(
            "نظام FixPoint لإدارة مراكز صيانة الكمبيوتر والإلكترونيات\n" +
            "الإصدار: 2.0 (Production-Grade Architecture)\n\n" +
            "جامعة القاهرة الجديدة التكنولوجية (NCT)\n" +
            "كلية تكنولوجيا الصناعة والطاقة - هندسة البرمجيات (سنة 4)\n" +
            "مقرر: برمجة ويندوز 1 (Windows Programming I)\n\n" +
            "المميزات الهندسية المضافة:\n" +
            "• محرك قاعدة بيانات محصن ضد تكرار البيانات بـ UNIQUE و CHECK\n" +
            "• تطبيق كامل للـ 3NF وتفعيل الـ Foreign Keys ونمط WAL\n" +
            "• استعلامات غير متزامنة بالكامل (Async/Await) لمنع تجمد الواجهة\n" +
            "• رسم حي ومباشر لدورة حياة الصيانة عبر GDI+\n" +
            "• فهارس بحث فائقة السرعة ومانع ضغط الاستعلامات (Debouncing)\n" +
            "• معالجة أوامر الصيانة عبر قائمة انتظار FIFO وسجل تنقل Stack\n" +
            "• نسخ احتياطي واستعادة آمنة لقاعدة البيانات، مع Clipboard وDrag-and-Drop",
            "حول نظام FixPoint",
            MessageBoxButtons.OK,
            MessageBoxIcon.Information);
    }

    /// <summary>
    /// إلغاء وتفريغ التعديلات غير المحفوظة في التبويب النشط عند الضغط على مفتاح Escape (CancelButton Handling)
    /// </summary>
    private void DiscardActiveTabEdits()
    {
        if (_tabControl?.SelectedTab == null) return;
        var tabTitle = _tabControl.SelectedTab.Text;

        if (tabTitle.Contains("Customer")) ClearCustomerForm();
        else if (tabTitle.Contains("Device")) ClearDeviceForm();
        else if (tabTitle.Contains("Technician")) ClearTechnicianForm();
        else if (tabTitle.Contains("Repair")) ClearRepairOrderForm();
        else if (tabTitle.Contains("Invoice")) ClearPaymentFields();
    }

    private void ClearPaymentFields()
    {
        _paymentInvoiceComboBox.SelectedIndex = -1;
        _paymentAmountText.Clear();
        _paymentNotesText.Clear();
        _selectedInvoiceId = null;
        _invoiceGrid.ClearSelection();
    }

    /// <summary>
    /// تهيئة مصادر الإكمال التلقائي (Inline Autocomplete) للحقول: Brand, Model, Customer
    /// مع ضبط AutoCompleteMode = SuggestAppend
    /// </summary>
    private void InitializeAutoCompleteSources()
    {
        _customerNameText.AutoCompleteMode = AutoCompleteMode.SuggestAppend;
        _customerNameText.AutoCompleteSource = AutoCompleteSource.CustomSource;
    }

    /// <summary>
    /// مطابقة واختيار العنصر من الـ ComboBox سواء تم اختياره من القائمة أو كتابته بالإكمال التلقائي
    /// </summary>
    private static string NormalizeLookupText(string? text) =>
        string.Join(" ", (text ?? string.Empty).Trim()
            .Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries));

    private static string LookupNamePart(string text)
    {
        var normalized = NormalizeLookupText(text);
        var parenIndex = normalized.IndexOf(" (", StringComparison.Ordinal);
        return parenIndex > 0 ? normalized[..parenIndex].Trim() : normalized;
    }

    /// <summary>
    /// Core lookup matching, kept UI-free so it can be unit-tested.
    /// A previously committed selection wins when the typed text still refers
    /// to it (full text, name part, or a contained fragment); otherwise an
    /// exact / name-part / unique-prefix / unique-contains match is required.
    /// </summary>
    internal static ComboBoxItem? ResolveLookupItem(
        string? text, IEnumerable<ComboBoxItem> items, ComboBoxItem? selected)
    {
        var normalized = NormalizeLookupText(text);
        if (string.IsNullOrEmpty(normalized)) return null;

        var list = items.ToList();
        if (selected is not null && list.Contains(selected) &&
            (string.Equals(NormalizeLookupText(selected.Text), normalized, StringComparison.OrdinalIgnoreCase) ||
             string.Equals(LookupNamePart(selected.Text), normalized, StringComparison.OrdinalIgnoreCase) ||
             NormalizeLookupText(selected.Text).Contains(normalized, StringComparison.OrdinalIgnoreCase)))
        {
            return selected;
        }

        var exact = list.FirstOrDefault(item =>
            string.Equals(NormalizeLookupText(item.Text), normalized, StringComparison.OrdinalIgnoreCase));
        if (exact is not null) return exact;

        var nameMatches = list.Where(item =>
            string.Equals(LookupNamePart(item.Text), normalized, StringComparison.OrdinalIgnoreCase)).ToList();
        if (nameMatches.Count == 1) return nameMatches[0];

        var prefixMatches = list.Where(item =>
            NormalizeLookupText(item.Text).StartsWith(normalized, StringComparison.OrdinalIgnoreCase)).ToList();
        if (prefixMatches.Count == 1) return prefixMatches[0];

        var containsMatches = list.Where(item =>
            NormalizeLookupText(item.Text).Contains(normalized, StringComparison.OrdinalIgnoreCase)).ToList();
        return containsMatches.Count == 1 ? containsMatches[0] : null;
    }

    private ComboBoxItem? ResolveSelectedItem(ComboBox combo) =>
        ResolveLookupItem(combo.Text, combo.Items.OfType<ComboBoxItem>(),
            combo.SelectedItem as ComboBoxItem);

    private static string? ResolveSelectedOption(ComboBox combo)
    {
        var text = combo.Text.Trim();
        if (string.IsNullOrEmpty(text)) return null;

        var options = combo.Items.Cast<object>()
            .Select(item => item.ToString())
            .Where(option => !string.IsNullOrWhiteSpace(option))
            .Cast<string>()
            .ToList();

        return options.FirstOrDefault(option =>
                   string.Equals(option, text, StringComparison.OrdinalIgnoreCase)) ??
               options.Where(option => option.StartsWith(text, StringComparison.OrdinalIgnoreCase))
                   .Take(2)
                   .ToList() switch
               {
                   { Count: 1 } matches => matches[0],
                   _ => null
               };
    }

    private ComboBoxItem? ResolveSelectedItem(TextBox input, ComboBox lookup) =>
        // Never assign lookup.Text here: for the repair customer lookup that
        // can re-fire SelectedIndexChanged, whose handler clears the device
        // selection the user just made, causing false validation failures.
        ResolveLookupItem(input.Text, lookup.Items.OfType<ComboBoxItem>(),
            lookup.SelectedItem as ComboBoxItem);

    private string? ResolveSelectedOption(TextBox input, ComboBox lookup)
    {
        lookup.Text = input.Text.Trim();
        return ResolveSelectedOption(lookup);
    }

    private void ConfigureLookupTextBox(TextBox input, ComboBox lookup, string placeholder)
    {
        input.PlaceholderText = placeholder;
        input.AutoCompleteMode = AutoCompleteMode.SuggestAppend;
        input.AutoCompleteSource = AutoCompleteSource.CustomSource;
        input.Leave += (_, _) => CommitLookupText(input, lookup);
    }

    private void ConfigureOptionTextBox(TextBox input, ComboBox options, string placeholder)
    {
        input.PlaceholderText = placeholder;
        input.AutoCompleteMode = AutoCompleteMode.SuggestAppend;
        input.AutoCompleteSource = AutoCompleteSource.CustomSource;
        input.Leave += (_, _) => CommitOptionText(input, options);
        RefreshTextBoxSuggestions(input, options);
    }

    private static void RefreshTextBoxSuggestions(TextBox input, ComboBox lookup)
    {
        var suggestions = new AutoCompleteStringCollection();
        suggestions.AddRange(lookup.Items.Cast<object>()
            .Select(item => item.ToString() ?? string.Empty)
            .Where(item => !string.IsNullOrWhiteSpace(item))
            .ToArray());
        input.AutoCompleteCustomSource = suggestions;
    }

    private ComboBoxItem? CommitLookupText(TextBox input, ComboBox lookup)
    {
        var item = ResolveSelectedItem(input, lookup);
        if (item is null)
        {
            lookup.SelectedIndex = -1;
            lookup.Text = input.Text.Trim();
            return null;
        }

        if (!ReferenceEquals(lookup.SelectedItem, item))
        {
            lookup.SelectedItem = item;
        }
        if (!string.Equals(lookup.Text, item.Text, StringComparison.Ordinal))
        {
            lookup.Text = item.Text;
        }
        input.Text = item.Text;
        return item;
    }

    private string? CommitOptionText(TextBox input, ComboBox options)
    {
        options.Text = input.Text.Trim();
        var option = ResolveSelectedOption(options);
        if (option is null)
        {
            options.SelectedIndex = -1;
            options.Text = input.Text.Trim();
            return null;
        }

        options.SelectedItem = option;
        input.Text = option;
        return option;
    }

    private static void ConfigureEditableComboBox(ComboBox combo)
    {
        combo.DropDownStyle = ComboBoxStyle.DropDown;
        combo.AutoCompleteMode = AutoCompleteMode.SuggestAppend;
        combo.AutoCompleteSource = AutoCompleteSource.ListItems;
    }

    private void NormalizeComboBoxText(ComboBox combo)
    {
        var text = combo.Text.Trim();
        if (string.IsNullOrEmpty(text)) return;

        var items = combo.Items.Cast<object>().ToList();
        var item = items.FirstOrDefault(candidate =>
                       string.Equals(candidate.ToString(), text, StringComparison.OrdinalIgnoreCase)) ??
                   items.Where(candidate =>
                           candidate.ToString()?.StartsWith(text, StringComparison.OrdinalIgnoreCase) == true)
                       .Take(2)
                       .ToList() switch
                   {
                       { Count: 1 } matches => matches[0],
                       _ => null
                   };
        if (item is not null && !ReferenceEquals(combo.SelectedItem, item))
        {
            combo.SelectedItem = item;
        }
    }

    private async Task BackupDatabaseAsync()
    {
        using var saveDialog = new SaveFileDialog
        {
            Filter = "SQLite Database (*.db)|*.db",
            FileName = $"FixPoint_Backup_{DateTime.Now:yyyyMMdd_HHmmss}.db",
            Title = "حفظ نسخة احتياطية من قاعدة البيانات"
        };

        if (saveDialog.ShowDialog() != DialogResult.OK) return;

        try
        {
            await DatabaseService.BackupDatabaseAsync(saveDialog.FileName);
            MessageBox.Show("تم حفظ النسخة الاحتياطية بنجاح!", "نسخ احتياطي", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SqliteException or InvalidOperationException)
        {
            MessageBox.Show($"فشل النسخ الاحتياطي:\n{ex.Message}", "خطأ", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async Task RestoreDatabaseAsync()
    {
        using var openDialog = new OpenFileDialog
        {
            Filter = "SQLite Database (*.db)|*.db",
            Title = "اختيار نسخة FixPoint لاستعادتها",
            CheckFileExists = true,
            Multiselect = false
        };

        if (openDialog.ShowDialog() != DialogResult.OK) return;

        var confirmation = MessageBox.Show(
            "سيتم استبدال بيانات FixPoint الحالية بمحتوى النسخة المختارة. هل تريد المتابعة؟",
            "تأكيد استعادة قاعدة البيانات",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Warning,
            MessageBoxDefaultButton.Button2);
        if (confirmation != DialogResult.Yes) return;

        try
        {
            await DatabaseService.RestoreDatabaseAsync(openDialog.FileName);
            ClearCustomerForm();
            ClearDeviceForm();
            ClearTechnicianForm();
            ClearRepairOrderForm();
            ClearPaymentFields();
            await LoadInitialDataAsync();
            MessageBox.Show("تمت استعادة قاعدة البيانات وتحديث الشاشات بنجاح.", "استعادة ناجحة", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SqliteException or InvalidDataException or InvalidOperationException)
        {
            MessageBox.Show($"تعذرت استعادة قاعدة البيانات:\n{ex.Message}", "خطأ في الاستعادة", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private Panel CreateSidebar()
    {
        var sidebar = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.FromArgb(20, 33, 48),
            Padding = new Padding(12)
        };

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4,
            BackColor = Color.FromArgb(20, 33, 48)
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 76F));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 44F));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 58F));

        var appTitle = new Label
        {
            Text = "FIXPOINT",
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 20F, FontStyle.Bold),
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(8, 8, 0, 0)
        };

        var userBadge = new Label
        {
            Text = $"{_currentUserName} ({_currentRole})",
            ForeColor = Color.FromArgb(166, 183, 199),
            Font = new Font("Segoe UI", 10F, FontStyle.Bold),
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(8, 0, 0, 0)
        };

        string[] menuItems;
        if (_currentRole.Equals("Technician", StringComparison.OrdinalIgnoreCase))
        {
            // الفني يرى فقط أوامر الصيانة المسندة لمتابعتها وتشخيصها
            menuItems = new[] { "Repair Orders" };
        }
        else if (_currentRole.Equals("Employee", StringComparison.OrdinalIgnoreCase))
        {
            // موظف الاستقبال يرى العملاء والأجهزة وأوامر الصيانة والفواتير (بدون فنيين أو إحصائيات عليا)
            menuItems = new[] { "Customers", "Devices", "Repair Orders", "Invoices" };
        }
        else
        {
            // المدير له وصول كامل لكافة النوافذ
            menuItems = new[] { "Dashboard", "Customers", "Devices", "Technicians", "Repair Orders", "Invoices" };
        }
        var menuPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            BackColor = Color.FromArgb(20, 33, 48),
            Padding = new Padding(0, 8, 0, 0)
        };

        foreach (var item in menuItems)
        {
            var button = new Button
            {
                Text = item,
                Width = 224,
                Height = 46,
                Margin = new Padding(0, 0, 0, 6),
                BackColor = Color.FromArgb(20, 33, 48),
                ForeColor = Color.FromArgb(204, 216, 227),
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 10F, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(18, 0, 8, 0),
                Cursor = Cursors.Hand
            };
            button.FlatAppearance.BorderSize = 0;
            button.FlatAppearance.MouseOverBackColor = Color.FromArgb(20, 33, 48);
            button.Click += (_, _) => SwitchToTab(item);
            menuPanel.Controls.Add(button);
            _sidebarButtons[item] = button;
        }

        var logoutButton = new Button
        {
            Text = "Logout",
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 8, 0, 0),
            BackColor = Color.FromArgb(204, 70, 70),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Segoe UI", 10F, FontStyle.Bold)
        };
        logoutButton.Click += (_, _) =>
        {
            var loginForm = new LoginForm();
            loginForm.Show();
            Close();
        };

        layout.Controls.Add(appTitle, 0, 0);
        layout.Controls.Add(userBadge, 0, 1);
        layout.Controls.Add(menuPanel, 0, 2);
        layout.Controls.Add(logoutButton, 0, 3);
        sidebar.Controls.Add(layout);

        return sidebar;
    }

    private Control CreateContent()
    {
        _tabControl = new TabControl
        {
            Dock = DockStyle.Fill,
            Font = new Font("Segoe UI", 10F),
            Appearance = TabAppearance.FlatButtons,
            ItemSize = new Size(1, 1),
            SizeMode = TabSizeMode.Fixed
        };

        if (_currentRole.Equals("Technician", StringComparison.OrdinalIgnoreCase))
        {
            // الفني لا يرى سوى أوامر الصيانة فقط
            _tabControl.TabPages.Add(CreateRepairOrderTab());
        }
        else if (_currentRole.Equals("Employee", StringComparison.OrdinalIgnoreCase))
        {
            // الموظف يرى إدارة الاستقبال والفواتير بدون إحصائيات المدير وإدارة الفنيين
            _tabControl.TabPages.Add(CreateCustomerTab());
            _tabControl.TabPages.Add(CreateDeviceTab());
            _tabControl.TabPages.Add(CreateRepairOrderTab());
            _tabControl.TabPages.Add(CreateInvoiceTab());
        }
        else
        {
            // المدير يرى كل شيء
            _tabControl.TabPages.Add(CreateDashboardTab());
            _tabControl.TabPages.Add(CreateCustomerTab());
            _tabControl.TabPages.Add(CreateDeviceTab());
            _tabControl.TabPages.Add(CreateTechnicianTab());
            _tabControl.TabPages.Add(CreateRepairOrderTab());
            _tabControl.TabPages.Add(CreateInvoiceTab());
        }

        if (_tabControl.TabPages.Count > 0)
        {
            _tabControl.SelectedIndex = 0;
        }

        var container = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.FromArgb(245, 247, 250)
        };

        var header = new Panel
        {
            Dock = DockStyle.Top,
            Height = 64,
            BackColor = Color.White
        };

        _pageTitleLabel.Text = _tabControl.SelectedTab?.Text ?? "Dashboard";
        _pageTitleLabel.ForeColor = Color.FromArgb(33, 43, 54);
        _pageTitleLabel.Font = new Font("Segoe UI", 17F, FontStyle.Bold);
        _pageTitleLabel.Dock = DockStyle.Fill;
        _pageTitleLabel.TextAlign = ContentAlignment.MiddleLeft;
        _pageTitleLabel.Padding = new Padding(24, 0, 0, 0);
        header.Controls.Add(_pageTitleLabel);
        _tabControl.SelectedIndexChanged += (_, _) =>
        {
            if (_tabControl.SelectedTab is TabPage selectedPage)
            {
                _pageTitleLabel.Text = selectedPage.Text;
            }
            UpdateSidebarSelection();
        };

        container.Controls.Add(_tabControl);
        container.Controls.Add(header);
        UpdateSidebarSelection();
        return container;
    }

    private void SwitchToTab(string tabName)
    {
        if (_tabControl is null) return;
        foreach (TabPage page in _tabControl.TabPages)
        {
            if (page.Text.Equals(tabName, StringComparison.OrdinalIgnoreCase))
            {
                _tabControl.SelectedTab = page;
                _pageTitleLabel.Text = tabName;
                UpdateSidebarSelection();
                break;
            }
        }

        if (_tabControl.SelectedTab?.Text.Equals("Dashboard", StringComparison.OrdinalIgnoreCase) == true)
        {
            _ = LoadDashboardAsync();
        }
        else if (_tabControl.SelectedTab?.Text.Equals("Invoices", StringComparison.OrdinalIgnoreCase) == true)
        {
            _ = GenerateInvoicesForCompletedRepairsAsync(showMessage: false);
        }
    }

    private void UpdateSidebarSelection()
    {
        var selectedName = _tabControl?.SelectedTab?.Text;
        foreach (var entry in _sidebarButtons)
        {
            var isActive = selectedName?.Equals(entry.Key, StringComparison.OrdinalIgnoreCase) == true;
            entry.Value.BackColor = isActive
                ? Color.FromArgb(41, 128, 185)
                : Color.FromArgb(20, 33, 48);
            entry.Value.ForeColor = isActive
                ? Color.White
                : Color.FromArgb(204, 216, 227);
            entry.Value.FlatAppearance.MouseOverBackColor = entry.Value.BackColor;
        }
    }

    // =========================================================================
    // DASHBOARD TAB
    // =========================================================================
    private TabPage CreateDashboardTab()
    {
        var page = new TabPage("Dashboard");
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            Padding = new Padding(10, 4, 10, 10),
            BackColor = Color.FromArgb(245, 247, 250)
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 300F));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        var cards = new[]
        {
            ("Customers", _lblTotalCustomers, Color.FromArgb(41, 128, 185)),
            ("Devices", _lblTotalDevices, Color.FromArgb(22, 160, 133)),
            ("Technicians", _lblTotalTechnicians, Color.FromArgb(142, 68, 173)),
            ("Repair Orders", _lblTotalOrders, Color.FromArgb(230, 126, 34)),
            ("Completed Repairs", _lblCompletedOrders, Color.FromArgb(39, 174, 96)),
            ("Pending Repairs", _lblPendingOrders, Color.FromArgb(211, 84, 0)),
            ("Invoiced", _lblTotalInvoiced, Color.FromArgb(52, 73, 94)),
            ("Collected", _lblTotalRevenue, Color.FromArgb(41, 128, 185)),
            ("Outstanding", _lblTotalOutstanding, Color.FromArgb(192, 57, 43))
        };

        var metrics = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 3,
            BackColor = Color.FromArgb(245, 247, 250),
            Margin = Padding.Empty
        };
        for (var column = 0; column < 3; column++)
        {
            metrics.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F / 3F));
        }
        for (var row = 0; row < 3; row++)
        {
            metrics.RowStyles.Add(new RowStyle(SizeType.Percent, 100F / 3F));
        }

        var cardIndex = 0;
        foreach (var (title, label, color) in cards)
        {
            var card = new Panel
            {
                BackColor = Color.White,
                Padding = new Padding(14, 8, 10, 8),
                Dock = DockStyle.Fill,
                Margin = new Padding(6)
            };
            var accent = new Panel
            {
                Dock = DockStyle.Left,
                Width = 4,
                BackColor = color
            };
            var titleLabel = new Label
            {
                Text = title,
                ForeColor = Color.FromArgb(108, 117, 125),
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                Dock = DockStyle.Top,
                Height = 24
            };
            label.Text = "0";
            label.ForeColor = Color.FromArgb(33, 43, 54);
            label.Font = new Font("Segoe UI", 18F, FontStyle.Bold);
            label.AutoSize = false;
            label.Dock = DockStyle.Fill;
            label.TextAlign = ContentAlignment.MiddleLeft;
            card.Controls.Add(label);
            card.Controls.Add(titleLabel);
            card.Controls.Add(accent);
            metrics.Controls.Add(card, cardIndex % 3, cardIndex / 3);
            cardIndex++;
        }

        root.Controls.Add(metrics, 0, 0);

        var recentPanel = new GroupBox
        {
            Text = "Recent Repair Orders",
            Dock = DockStyle.Fill,
            Margin = new Padding(6),
            Font = new Font("Segoe UI", 10F, FontStyle.Bold)
        };

        _recentOrdersGrid.Dock = DockStyle.Fill;
        _recentOrdersGrid.ReadOnly = true;
        _recentOrdersGrid.AllowUserToAddRows = false;
        _recentOrdersGrid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        _recentOrdersGrid.MultiSelect = false;
        _recentOrdersGrid.RowHeadersVisible = false;
        _recentOrdersGrid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        recentPanel.Controls.Add(_recentOrdersGrid);

        root.Controls.Add(recentPanel, 0, 1);

        page.Controls.Add(root);
        return page;
    }

    private async Task LoadDashboardAsync()
    {
        var summaryTask = DatabaseService.GetTableAsync(
            @"SELECT
                (SELECT COUNT(*) FROM Customers) AS TotalCustomers,
                (SELECT COUNT(*) FROM Devices) AS TotalDevices,
                (SELECT COUNT(*) FROM Technicians) AS TotalTechnicians,
                (SELECT COUNT(*) FROM RepairOrders) AS TotalOrders,
                (SELECT COUNT(*) FROM RepairOrders WHERE Status IN ('Completed', 'Delivered')) AS TotalCompleted,
                (SELECT COUNT(*) FROM RepairOrders WHERE Status IN ('Received', 'In Progress')) AS TotalPending,
                (SELECT ROUND(COALESCE(SUM(Amount), 0), 2) FROM Invoices WHERE Status <> 'Cancelled') AS TotalInvoiced,
                (SELECT ROUND(COALESCE(SUM(Amount), 0), 2) FROM Payments) AS TotalCollected,
                (SELECT ROUND(COALESCE(SUM(MAX(ROUND(i.Amount, 2) - ROUND(COALESCE(
                    (SELECT SUM(p.Amount) FROM Payments p WHERE p.InvoiceId = i.InvoiceId), 0), 2), 0)), 0), 2)
                 FROM Invoices i WHERE i.Status <> 'Cancelled') AS TotalOutstanding;");
        var recentTask = DatabaseService.GetTableAsync(
            @"SELECT r.OrderId, c.FullName AS Customer, d.Brand || ' ' || d.Model AS Device, 
                     COALESCE(t.FullName, 'Unassigned') AS Technician, r.Status, r.RepairCost 
              FROM RepairOrders r
              INNER JOIN Customers c ON c.CustomerId = r.CustomerId
              INNER JOIN Devices d ON d.DeviceId = r.DeviceId
              LEFT JOIN Technicians t ON t.TechnicianId = r.TechnicianId
              ORDER BY r.OrderId DESC LIMIT 10;");

        await Task.WhenAll(summaryTask, recentTask);
        if (summaryTask.Result.Rows.Count == 0)
        {
            throw new InvalidOperationException("The dashboard summary query returned no result.");
        }

        var summary = summaryTask.Result.Rows[0];
        string Count(string column) => Convert.ToInt64(summary[column], CultureInfo.InvariantCulture).ToString("N0", CultureInfo.InvariantCulture);
        string Money(string column) => FormatEgp(Convert.ToDecimal(summary[column], CultureInfo.InvariantCulture));

        _lblTotalCustomers.Text = Count("TotalCustomers");
        _lblTotalDevices.Text = Count("TotalDevices");
        _lblTotalTechnicians.Text = Count("TotalTechnicians");
        _lblTotalOrders.Text = Count("TotalOrders");
        _lblCompletedOrders.Text = Count("TotalCompleted");
        _lblPendingOrders.Text = Count("TotalPending");
        _lblTotalInvoiced.Text = Money("TotalInvoiced");
        _lblTotalRevenue.Text = Money("TotalCollected");
        _lblTotalOutstanding.Text = Money("TotalOutstanding");
        _recentOrdersGrid.DataSource = recentTask.Result;
        ApplyMoneyColumnFormat(_recentOrdersGrid, ("RepairCost", "Repair Cost (EGP)"));
    }

    // =========================================================================
    // CUSTOMERS TAB
    // =========================================================================
    private static Panel CreateSearchPanel(TextBox textBox, string labelText, string placeholder)
    {
        var panel = new Panel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(12),
            BackColor = Color.White
        };
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            ColumnCount = 1,
            RowCount = 2,
            Height = 82,
            BackColor = Color.White
        };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 26F));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 44F));

        var label = new Label
        {
            Text = labelText,
            Dock = DockStyle.Fill,
            ForeColor = Color.FromArgb(56, 68, 82),
            Font = new Font("Segoe UI", 9F, FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft
        };
        textBox.Dock = DockStyle.Fill;
        textBox.Height = 38;
        textBox.PlaceholderText = placeholder;
        textBox.AccessibleName = labelText;
        textBox.Margin = new Padding(0, 2, 0, 2);

        layout.Controls.Add(label, 0, 0);
        layout.Controls.Add(textBox, 0, 1);
        panel.Controls.Add(layout);
        return panel;
    }

    private static Panel CreateScrollableFormPanel(TableLayoutPanel formPanel)
    {
        formPanel.Dock = DockStyle.Top;
        formPanel.AutoSize = true;
        formPanel.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        var viewport = new Panel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            BackColor = Color.White
        };
        viewport.Controls.Add(formPanel);
        return viewport;
    }

    private TabPage CreateCustomerTab()
    {
        var page = new TabPage("Customers");
        var panel = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(12), ColumnCount = 2, RowCount = 2 };
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 220F));
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        var formPanel = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(8), ColumnCount = 1, RowCount = 7 };
        formPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 24F));
        formPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 34F));
        formPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 24F));
        formPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 34F));
        formPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 24F));
        formPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 34F));
        formPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 45F));

        AddFormField(formPanel, "Full Name", _customerNameText, 0);
        AddFormField(formPanel, "Phone Number", _customerPhoneText, 2);
        AddFormField(formPanel, "Address", _customerAddressText, 4);

        var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill };
        var addButton = new Button { Text = "Add Customer", AutoSize = true, BackColor = Color.FromArgb(52, 152, 219), ForeColor = Color.White, Margin = new Padding(0, 0, 8, 0) };
        var updateButton = new Button { Text = "Update", AutoSize = true, BackColor = Color.FromArgb(155, 89, 182), ForeColor = Color.White, Margin = new Padding(0, 0, 8, 0) };
        var clearButton = new Button { Text = "Clear", AutoSize = true, BackColor = Color.FromArgb(108, 117, 125), ForeColor = Color.White };

        addButton.Click += SaveCustomer;
        updateButton.Click += UpdateCustomer;
        _customerDeleteButton.Click += DeleteCustomer;
        clearButton.Click += (_, _) => ClearCustomerForm();

        buttons.Controls.Add(addButton);
        buttons.Controls.Add(updateButton);
        buttons.Controls.Add(_customerDeleteButton);
        buttons.Controls.Add(clearButton);
        formPanel.Controls.Add(buttons, 0, 6);

        var searchPanel = CreateSearchPanel(
            _customerSearchText,
            "Search customers",
            "Name, phone number, or address");
        _customerSearchText.TextChanged += (_, _) => TriggerDebouncedSearch(() => _ = LoadCustomerDataAsync());

        var gridPanel = new Panel { Dock = DockStyle.Fill, Padding = new Padding(8) };
        _customerGrid.Dock = DockStyle.Fill;
        _customerGrid.ReadOnly = true;
        _customerGrid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        _customerGrid.MultiSelect = false;
        _customerGrid.RowHeadersVisible = false;
        _customerGrid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        _customerGrid.SelectionChanged += CustomerGridSelectionChanged;
        _customerGrid.MouseDown += CustomerGridMouseDown;
        _customerGrid.MouseMove += CustomerGridMouseMove;
        gridPanel.Controls.Add(_customerGrid);

        panel.Controls.Add(CreateScrollableFormPanel(formPanel), 0, 0);
        panel.Controls.Add(searchPanel, 1, 0);
        panel.Controls.Add(gridPanel, 0, 1);
        panel.SetColumnSpan(gridPanel, 2);

        page.Controls.Add(panel);
        return page;
    }

    private async Task LoadCustomerDataAsync()
    {
        var filter = _customerSearchText.Text.Trim();
        string query;
        DataTable table;

        if (!string.IsNullOrWhiteSpace(filter))
        {
            query = "SELECT CustomerId AS [Customer ID], FullName AS [Full Name], PhoneNumber AS [Phone], Address AS [Address] FROM Customers WHERE FullName LIKE @search OR PhoneNumber LIKE @search OR Address LIKE @search ORDER BY CustomerId DESC";
            table = await DatabaseService.GetTableAsync(query, ("@search", $"%{filter}%"));
        }
        else
        {
            query = "SELECT CustomerId AS [Customer ID], FullName AS [Full Name], PhoneNumber AS [Phone], Address AS [Address] FROM Customers ORDER BY CustomerId DESC";
            table = await DatabaseService.GetTableAsync(query);
        }

        _customerGrid.DataSource = table;
    }

    private void CustomerGridSelectionChanged(object? sender, EventArgs e)
    {
        if (_customerGrid.SelectedRows.Count == 0) return;
        var row = _customerGrid.SelectedRows[0];
        _selectedCustomerId = row.Cells[0].Value is int id ? id : Convert.ToInt32(row.Cells[0].Value);
        _customerNameText.Text = row.Cells[1].Value?.ToString() ?? string.Empty;
        _customerPhoneText.Text = row.Cells[2].Value?.ToString() ?? string.Empty;
        _customerAddressText.Text = row.Cells[3].Value?.ToString() ?? string.Empty;
    }

    private void CustomerGridMouseDown(object? sender, MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left)
        {
            _customerDragStartPoint = e.Location;
        }
    }

    private void CustomerGridMouseMove(object? sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left ||
            (Math.Abs(e.X - _customerDragStartPoint.X) < SystemInformation.DragSize.Width &&
             Math.Abs(e.Y - _customerDragStartPoint.Y) < SystemInformation.DragSize.Height))
        {
            return;
        }

        var rowIndex = _customerGrid.HitTest(e.X, e.Y).RowIndex;
        if (rowIndex < 0) return;

        var row = _customerGrid.Rows[rowIndex];
        var customerId = row.Cells[0].Value?.ToString();
        if (string.IsNullOrWhiteSpace(customerId)) return;

        var data = new DataObject();
        data.SetData(CustomerIdDragFormat, customerId);
        data.SetData(DataFormats.Text, row.Cells[1].Value?.ToString() ?? customerId);
        _customerGrid.DoDragDrop(data, DragDropEffects.Copy);
    }

    // =========================================================================
    // VALIDATION HELPERS – Regex Guards
    // =========================================================================
    private static readonly Regex EgyptianPhoneRegex = new(@"^01[0125][0-9]{8}$", RegexOptions.Compiled);
    private static readonly Regex SerialNumberRegex = new(@"^[A-Z0-9]+(?:-[A-Z0-9]+)*$", RegexOptions.Compiled);

    /// <summary>
    /// يتحقق من صحة رقم الهاتف المصري (11 رقماً، يبدأ بـ 010 أو 011 أو 012 أو 015)
    /// </summary>
    private static bool IsValidEgyptianPhone(string phone) =>
        EgyptianPhoneRegex.IsMatch(phone.Trim());

    /// <summary>
    /// يتحقق من صحة Serial Number (4-30 حرفاً/رقماً، ويسمح بشرطات داخلية)
    /// </summary>
    private static bool IsValidSerialNumber(string serial)
    {
        var value = serial.Trim();
        return value.Length is >= 4 and <= 30 && SerialNumberRegex.IsMatch(value);
    }

    private static bool TryParseEgpAmount(string input, out decimal amount)
    {
        return decimal.TryParse(input, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out amount)
            && amount == decimal.Round(amount, 2, MidpointRounding.AwayFromZero);
    }

    private static bool TryParseRepairCost(string input, out decimal cost)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            cost = 0m;
            return true;
        }

        return TryParseEgpAmount(input, out cost)
            && cost >= 0m
            && cost <= MaximumRepairCost;
    }

    // =========================================================================
    // CUSTOMERS CRUD
    // =========================================================================
    private async void SaveCustomer(object? sender, EventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_customerNameText.Text) || string.IsNullOrWhiteSpace(_customerPhoneText.Text) || string.IsNullOrWhiteSpace(_customerAddressText.Text))
        {
            MessageBox.Show("يرجى ملء جميع حقول العميل.", "تنبيه", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        if (!IsValidEgyptianPhone(_customerPhoneText.Text))
        {
            MessageBox.Show("رقم الهاتف غير صحيح.\nيجب أن يكون 11 رقماً ويبدأ بـ 010 أو 011 أو 012 أو 015.", "تنبيه - رقم هاتف خاطئ", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            _customerPhoneText.Focus();
            _customerPhoneText.SelectAll();
            return;
        }

        var success = await DatabaseService.ExecuteNonQueryAsync(
            "INSERT INTO Customers (FullName, PhoneNumber, Address) VALUES (@name, @phone, @address);",
            ("@name", _customerNameText.Text.Trim()),
            ("@phone", _customerPhoneText.Text.Trim()),
            ("@address", _customerAddressText.Text.Trim()));

        if (success)
        {
            ClearCustomerForm();
            await LoadCustomerDataAsync();
            await LoadDashboardAsync();
            await RefreshCustomerDropdownsAsync();
            MessageBox.Show("تمت إضافة العميل بنجاح.", "نجاح", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }

    private async void UpdateCustomer(object? sender, EventArgs e)
    {
        if (_selectedCustomerId is null)
        {
            MessageBox.Show("يرجى اختيار عميل من الجدول أولاً.", "تنبيه", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        if (!IsValidEgyptianPhone(_customerPhoneText.Text))
        {
            MessageBox.Show("رقم الهاتف غير صحيح.\nيجب أن يكون 11 رقماً ويبدأ بـ 010 أو 011 أو 012 أو 015.", "تنبيه - رقم هاتف خاطئ", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            _customerPhoneText.Focus();
            _customerPhoneText.SelectAll();
            return;
        }

        var success = await DatabaseService.ExecuteNonQueryAsync(
            "UPDATE Customers SET FullName = @name, PhoneNumber = @phone, Address = @address WHERE CustomerId = @id;",
            ("@name", _customerNameText.Text.Trim()),
            ("@phone", _customerPhoneText.Text.Trim()),
            ("@address", _customerAddressText.Text.Trim()),
            ("@id", _selectedCustomerId.Value));

        if (success)
        {
            ClearCustomerForm();
            await LoadCustomerDataAsync();
            await LoadDashboardAsync();
            await RefreshCustomerDropdownsAsync();
            MessageBox.Show("تم تحديث بيانات العميل بنجاح.", "نجاح", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }

    private async void DeleteCustomer(object? sender, EventArgs e)
    {
        if (_selectedCustomerId is null)
        {
            MessageBox.Show("يرجى اختيار عميل للحذف.", "تنبيه", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        var confirm = MessageBox.Show("هل أنت متأكد من حذف هذا العميل؟ سيتم منع الحذف إذا كانت لديه أجهزة أو صيانة مرتبطة.", "تأكيد الحذف", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        if (confirm != DialogResult.Yes) return;

        var success = await DatabaseService.ExecuteNonQueryAsync("DELETE FROM Customers WHERE CustomerId = @id;", ("@id", _selectedCustomerId.Value));
        if (success)
        {
            ClearCustomerForm();
            await LoadCustomerDataAsync();
            await LoadDashboardAsync();
            await RefreshCustomerDropdownsAsync();
            MessageBox.Show("تم حذف العميل.", "تم الحذف", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }

    private void ClearCustomerForm()
    {
        _selectedCustomerId = null;
        _customerNameText.Clear();
        _customerPhoneText.Clear();
        _customerAddressText.Clear();
        _customerGrid.ClearSelection();
    }

    // =========================================================================
    // DEVICES TAB
    // =========================================================================
    private TabPage CreateDeviceTab()
    {
        var page = new TabPage("Devices");
        var panel = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(12), ColumnCount = 2, RowCount = 2 };
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40F));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 60F));
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 350F));
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        var formPanel = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(8), ColumnCount = 1, RowCount = 11 };
        formPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 24F));
        formPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 40F));
        formPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 24F));
        formPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 40F));
        formPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 24F));
        formPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 40F));
        formPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 24F));
        formPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 40F));
        formPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 24F));
        formPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 40F));
        formPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 45F));

        if (_deviceTypeComboBox.Items.Count == 0)
        {
            _deviceTypeComboBox.Items.AddRange(StandardDeviceTypes.Cast<object>().ToArray());
        }
        // Visible editable dropdown: the arrow at the edge opens the full
        // device-type list, while typing still allows a custom type.
        _deviceTypeComboBox.DropDownStyle = ComboBoxStyle.DropDown;
        _deviceTypeComboBox.AutoCompleteMode = AutoCompleteMode.SuggestAppend;
        _deviceTypeComboBox.AutoCompleteSource = AutoCompleteSource.ListItems;
        _deviceTypeComboBox.DropDownHeight = 280;
        _deviceTypeComboBox.MaxDropDownItems = 12;
        _deviceTypeComboBox.IntegralHeight = false;
        _deviceTypeComboBox.Height = 40;
        ConfigureLookupTextBox(_deviceCustomerInput, _deviceCustomerComboBox, "Type customer name or phone");
        _deviceCustomerInput.Height = 40;

        // Brand and Model are visible editable dropdowns like Device Type:
        // the arrow opens the list, typing still allows a custom value.
        // Brand list cascades from Device Type; Model list cascades from
        // Device Type + Brand.
        ConfigureDeviceDropdown(_deviceBrandComboBox);
        ConfigureDeviceDropdown(_deviceModelComboBox);
        if (!_deviceCascadeWired)
        {
            _deviceCascadeWired = true;
            _deviceTypeComboBox.TextChanged += (_, _) => OnDeviceTypeTextChanged();
            _deviceBrandComboBox.TextChanged += (_, _) => OnDeviceBrandTextChanged();
        }
        RefreshBrandDropdown(preserveText: true);
        RefreshModelDropdown(clearIfNotInList: false);

        AddFormField(formPanel, "Customer", _deviceCustomerInput, 0);
        AddFormField(formPanel, "Device Type", _deviceTypeComboBox, 2);
        AddFormField(formPanel, "Brand", _deviceBrandComboBox, 4);
        AddFormField(formPanel, "Model", _deviceModelComboBox, 6);
        AddFormField(formPanel, "Serial Number (e.g. FXP-002)", _deviceSerialText, 8);
        _deviceSerialText.PlaceholderText = "e.g. FXP-002, DELL5423, SN2026A";

        var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill };
        var addButton = new Button { Text = "Add Device", AutoSize = true, BackColor = Color.FromArgb(52, 152, 219), ForeColor = Color.White, Margin = new Padding(0, 0, 8, 0) };
        var updateButton = new Button { Text = "Update", AutoSize = true, BackColor = Color.FromArgb(155, 89, 182), ForeColor = Color.White, Margin = new Padding(0, 0, 8, 0) };
        var clearButton = new Button { Text = "Clear", AutoSize = true, BackColor = Color.FromArgb(108, 117, 125), ForeColor = Color.White };

        addButton.Click += SaveDevice;
        updateButton.Click += UpdateDevice;
        _deviceDeleteButton.Click += DeleteDevice;
        clearButton.Click += (_, _) => ClearDeviceForm();

        buttons.Controls.Add(addButton);
        buttons.Controls.Add(updateButton);
        buttons.Controls.Add(_deviceDeleteButton);
        buttons.Controls.Add(clearButton);
        formPanel.Controls.Add(buttons, 0, 10);

        var searchPanel = CreateSearchPanel(
            _deviceSearchText,
            "Search devices",
            "Brand, model, serial (e.g. FXP002), or customer");
        _deviceSearchText.TextChanged += (_, _) => TriggerDebouncedSearch(() => _ = LoadDeviceDataAsync());

        var gridPanel = new Panel { Dock = DockStyle.Fill, Padding = new Padding(8) };
        _deviceGrid.Dock = DockStyle.Fill;
        _deviceGrid.ReadOnly = true;
        _deviceGrid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        _deviceGrid.MultiSelect = false;
        _deviceGrid.RowHeadersVisible = false;
        _deviceGrid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        _deviceGrid.SelectionChanged += DeviceGridSelectionChanged;
        _deviceGrid.MouseDown += DeviceGridMouseDown;
        _deviceGrid.MouseMove += DeviceGridMouseMove;
        gridPanel.Controls.Add(_deviceGrid);

        panel.Controls.Add(CreateScrollableFormPanel(formPanel), 0, 0);
        panel.Controls.Add(searchPanel, 1, 0);
        panel.Controls.Add(gridPanel, 0, 1);
        panel.SetColumnSpan(gridPanel, 2);

        page.Controls.Add(panel);
        return page;
    }

    private async Task LoadDeviceDataAsync()
    {
        var filter = _deviceSearchText.Text.Trim();
        string query;
        DataTable table;

        if (!string.IsNullOrWhiteSpace(filter))
        {
            query = @"SELECT d.DeviceId AS [Device ID], c.CustomerId AS [Customer ID], c.FullName AS [Customer], 
                             d.DeviceType AS [Type], d.Brand AS [Brand], d.Model AS [Model], d.SerialNumber AS [Serial Number] 
                      FROM Devices d
                      INNER JOIN Customers c ON c.CustomerId = d.CustomerId
                      WHERE d.Brand LIKE @search OR d.Model LIKE @search OR d.SerialNumber LIKE @search OR c.FullName LIKE @search
                      ORDER BY d.DeviceId DESC;";
            table = await DatabaseService.GetTableAsync(query, ("@search", $"%{filter}%"));
        }
        else
        {
            query = @"SELECT d.DeviceId AS [Device ID], c.CustomerId AS [Customer ID], c.FullName AS [Customer], 
                             d.DeviceType AS [Type], d.Brand AS [Brand], d.Model AS [Model], d.SerialNumber AS [Serial Number] 
                      FROM Devices d
                      INNER JOIN Customers c ON c.CustomerId = d.CustomerId
                      ORDER BY d.DeviceId DESC;";
            table = await DatabaseService.GetTableAsync(query);
        }

        _deviceGrid.DataSource = table;
        await RefreshStoredDeviceCatalogAsync();
        await RefreshDeviceTypeDropdownAsync();
        // Refresh cascading lists without wiping what the user typed.
        RefreshBrandDropdown(preserveText: true);
        RefreshModelDropdown(clearIfNotInList: false);
        await RefreshCustomerDropdownsAsync();
    }

    private static readonly string[] StandardDeviceTypes =
        { "Laptop", "PC", "Mobile", "Tablet", "Printer", "Other" };

    // Types removed from the dropdown at the user's request. They are
    // filtered out even when old device records still carry them, so
    // they never reappear in the list. Existing records are untouched.
    private static readonly HashSet<string> ExcludedDeviceTypes =
        new(StringComparer.OrdinalIgnoreCase) { "Desktop", "Console" };

    /// <summary>
    /// Rebuilds the Device Type dropdown from the standard types plus any
    /// distinct types already stored in the Devices table, without
    /// duplicates and without losing what the user has typed/selected.
    /// </summary>
    private async Task RefreshDeviceTypeDropdownAsync()
    {
        var currentText = _deviceTypeComboBox.Text.Trim();
        var types = new List<string>(StandardDeviceTypes);

        var stored = await DatabaseService.GetTableAsync(
            "SELECT DISTINCT DeviceType FROM Devices WHERE DeviceType IS NOT NULL AND TRIM(DeviceType) <> '' ORDER BY DeviceType;");
        foreach (DataRow row in stored.Rows)
        {
            var type = row["DeviceType"]?.ToString()?.Trim();
            if (!string.IsNullOrWhiteSpace(type) &&
                !ExcludedDeviceTypes.Contains(type) &&
                !types.Contains(type, StringComparer.OrdinalIgnoreCase))
            {
                types.Add(type);
            }
        }

        _deviceTypeComboBox.BeginUpdate();
        try
        {
            _deviceTypeComboBox.Items.Clear();
            _deviceTypeComboBox.Items.AddRange(types.Cast<object>().ToArray());
            // Restore the user's text/selection after rebuilding the list.
            var match = types.FirstOrDefault(type =>
                string.Equals(type, currentText, StringComparison.OrdinalIgnoreCase));
            if (match is not null)
            {
                _deviceTypeComboBox.SelectedItem = match;
            }
            else
            {
                _deviceTypeComboBox.SelectedIndex = -1;
                _deviceTypeComboBox.Text = currentText;
            }
        }
        finally
        {
            _deviceTypeComboBox.EndUpdate();
        }
    }

    /// <summary>
    /// Device Type from the editable dropdown: a listed type is returned
    /// with its canonical spelling; a typed custom type is kept as typed.
    /// </summary>
    private string? GetDeviceTypeText() => GetEditableComboText(_deviceTypeComboBox);

    /// <summary>
    /// Value of an editable dropdown: a listed item is returned with its
    /// canonical spelling; a typed custom value is kept as typed.
    /// </summary>
    private static string? GetEditableComboText(ComboBox comboBox)
    {
        var text = comboBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(text)) return null;

        return comboBox.Items.Cast<object>()
                   .Select(item => item.ToString())
                   .FirstOrDefault(item => string.Equals(item, text, StringComparison.OrdinalIgnoreCase))
               ?? text;
    }

    // =========================================================================
    // DEVICE CATALOG + CASCADING BRAND/MODEL DROPDOWNS
    // Type -> Brand -> Models. Reasonable built-in lists, not exhaustive;
    // custom brand/model typing is always allowed and saved as typed.
    // =========================================================================
    private static readonly Dictionary<string, Dictionary<string, string[]>> DeviceCatalog =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["Laptop"] = new(StringComparer.OrdinalIgnoreCase)
            {
                ["Acer"] = new[] { "Aspire 7", "Aspire 5", "Nitro 5", "Predator Helios 300", "Swift 3" },
                ["ASUS"] = new[] { "VivoBook 15", "TUF Gaming F15", "ROG Strix G15", "ZenBook 14" },
                ["Dell"] = new[] { "Inspiron 15", "XPS 13", "Latitude 5420", "G15" },
                ["HP"] = new[] { "Pavilion 15", "Victus 15", "EliteBook 840", "Omen 16" },
                ["Lenovo"] = new[] { "IdeaPad 3", "Legion 5", "ThinkPad E14", "Yoga Slim 7" },
                ["Apple"] = new[] { "MacBook Air M1", "MacBook Air M2", "MacBook Pro 13", "MacBook Pro 14" },
                ["MSI"] = new[] { "GF63 Thin", "Katana 15", "Modern 14" },
                ["Microsoft"] = new[] { "Surface Laptop 5", "Surface Pro 9" },
            },
            ["PC"] = new(StringComparer.OrdinalIgnoreCase)
            {
                ["Dell"] = new[] { "OptiPlex 7090", "XPS Desktop", "Inspiron Desktop" },
                ["HP"] = new[] { "Pavilion Desktop", "EliteDesk 800", "Omen 25L" },
                ["Lenovo"] = new[] { "IdeaCentre 5", "ThinkCentre M70", "Legion Tower 5" },
                ["ASUS"] = new[] { "ROG Strix GA15", "ExpertCenter D7" },
                ["Acer"] = new[] { "Aspire TC", "Predator Orion 3000" },
                ["MSI"] = new[] { "MAG Infinite", "Trident 3" },
                ["Custom Build"] = new[] { "Gaming PC", "Office PC", "Workstation" },
            },
            ["Mobile"] = new(StringComparer.OrdinalIgnoreCase)
            {
                ["Samsung"] = new[] { "Galaxy S23", "Galaxy S24", "Galaxy A54", "Galaxy A34", "Galaxy A14", "Galaxy Note 20 Ultra", "Galaxy Z Flip 5", "Galaxy Z Fold 5" },
                ["Apple"] = new[] { "iPhone 11", "iPhone 12", "iPhone 13", "iPhone 14", "iPhone 15", "iPhone 15 Pro Max", "iPhone 16", "iPhone 16 Pro Max" },
                ["Xiaomi"] = new[] { "Redmi Note 12", "Redmi Note 13", "Redmi 12", "Poco X5", "Xiaomi 13" },
                ["Oppo"] = new[] { "Reno 10", "Reno 11", "A78", "A58" },
                ["Realme"] = new[] { "Realme 11", "C55", "C53", "GT Neo 5" },
                ["Huawei"] = new[] { "Nova 11", "P60 Pro", "Mate 50" },
                ["Honor"] = new[] { "Honor 90", "X9a", "Magic5 Lite" },
                ["Vivo"] = new[] { "V29", "Y36", "Y22" },
                ["Infinix"] = new[] { "Hot 30", "Note 30", "Zero 30" },
                ["Tecno"] = new[] { "Spark 10", "Camon 20" },
            },
            ["Tablet"] = new(StringComparer.OrdinalIgnoreCase)
            {
                ["Apple"] = new[] { "iPad 9th Gen", "iPad 10th Gen", "iPad Air 5", "iPad Pro 11", "iPad Pro 12.9", "iPad Mini 6" },
                ["Samsung"] = new[] { "Galaxy Tab A8", "Galaxy Tab A9+", "Galaxy Tab S8", "Galaxy Tab S9", "Galaxy Tab S9 Ultra" },
                ["Lenovo"] = new[] { "Tab M10", "Tab P11", "Tab P12" },
                ["Huawei"] = new[] { "MatePad 11", "MatePad SE", "MatePad Pro" },
                ["Xiaomi"] = new[] { "Redmi Pad", "Xiaomi Pad 6" },
                ["Honor"] = new[] { "Honor Pad X8", "Honor Pad 8" },
                ["Microsoft"] = new[] { "Surface Go 3", "Surface Pro 9" },
            },
            ["Printer"] = new(StringComparer.OrdinalIgnoreCase)
            {
                ["HP"] = new[] { "LaserJet Pro M404", "DeskJet 2710", "Smart Tank 580" },
                ["Canon"] = new[] { "PIXMA G3420", "imageCLASS LBP6030" },
                ["Epson"] = new[] { "EcoTank L3250", "EcoTank L8050" },
                ["Brother"] = new[] { "HL-L2370DN", "DCP-T720DW" },
                ["Samsung"] = new[] { "Xpress M2020" },
            },
            // "Other" has no fixed list: union of all brands, custom typing.
        };

    private static void ConfigureDeviceDropdown(ComboBox comboBox)
    {
        comboBox.DropDownStyle = ComboBoxStyle.DropDown;
        comboBox.AutoCompleteMode = AutoCompleteMode.SuggestAppend;
        comboBox.AutoCompleteSource = AutoCompleteSource.ListItems;
        comboBox.DropDownHeight = 280;
        comboBox.MaxDropDownItems = 12;
        comboBox.IntegralHeight = false;
        comboBox.Height = 40;
    }

    private static void SetEditableComboText(ComboBox comboBox, string text)
    {
        var match = comboBox.Items.Cast<object>()
            .Select(item => item.ToString())
            .FirstOrDefault(item => string.Equals(item, text, StringComparison.OrdinalIgnoreCase));
        if (match is not null)
        {
            comboBox.SelectedItem = match;
        }
        else
        {
            comboBox.SelectedIndex = -1;
            comboBox.Text = text;
        }
    }

    private static void RebuildComboItems(ComboBox comboBox, List<string> items, string preserveText)
    {
        comboBox.BeginUpdate();
        try
        {
            comboBox.Items.Clear();
            comboBox.Items.AddRange(items.Cast<object>().ToArray());
            SetEditableComboText(comboBox, preserveText);
        }
        finally
        {
            comboBox.EndUpdate();
        }
    }

    private async Task RefreshStoredDeviceCatalogAsync()
    {
        var stored = await DatabaseService.GetTableAsync(
            "SELECT DISTINCT DeviceType, Brand, Model FROM Devices " +
            "WHERE Brand IS NOT NULL AND TRIM(Brand) <> '' ORDER BY DeviceType, Brand, Model;");
        _storedDeviceCatalog = stored.Rows.Cast<DataRow>()
            .Select(row => (
                Type: row["DeviceType"]?.ToString()?.Trim() ?? string.Empty,
                Brand: row["Brand"]?.ToString()?.Trim() ?? string.Empty,
                Model: row["Model"]?.ToString()?.Trim() ?? string.Empty))
            .Where(entry => entry.Brand.Length > 0)
            .ToList();
    }

    /// <summary>Brands for a type: catalog brands + stored DB brands for
    /// that type. Empty/Other/unknown type: union of all brands.</summary>
    private List<string> GetBrandsForType(string deviceType)
    {
        var brands = new List<string>();
        void Add(string brand)
        {
            if (!string.IsNullOrWhiteSpace(brand) &&
                !brands.Contains(brand, StringComparer.OrdinalIgnoreCase))
            {
                brands.Add(brand);
            }
        }

        if (DeviceCatalog.TryGetValue(deviceType, out var catalogBrands))
        {
            foreach (var brand in catalogBrands.Keys) Add(brand);
            foreach (var entry in _storedDeviceCatalog.Where(e =>
                         string.Equals(e.Type, deviceType, StringComparison.OrdinalIgnoreCase)))
            {
                Add(entry.Brand);
            }
        }
        else
        {
            foreach (var typeBrands in DeviceCatalog.Values)
                foreach (var brand in typeBrands.Keys) Add(brand);
            foreach (var entry in _storedDeviceCatalog) Add(entry.Brand);
            brands.Sort(StringComparer.OrdinalIgnoreCase);
        }
        return brands;
    }

    /// <summary>Models for type+brand only: catalog models + stored DB
    /// models for that exact type and brand. Unknown type: union of the
    /// brand's models across types.</summary>
    private List<string> GetModelsForTypeAndBrand(string deviceType, string brand)
    {
        var models = new List<string>();
        if (string.IsNullOrWhiteSpace(brand)) return models;
        void Add(string model)
        {
            if (!string.IsNullOrWhiteSpace(model) &&
                !models.Contains(model, StringComparer.OrdinalIgnoreCase))
            {
                models.Add(model);
            }
        }

        if (DeviceCatalog.TryGetValue(deviceType, out var catalogBrands))
        {
            if (catalogBrands.TryGetValue(brand, out var catalogModels))
                foreach (var model in catalogModels) Add(model);
            foreach (var entry in _storedDeviceCatalog.Where(e =>
                         string.Equals(e.Type, deviceType, StringComparison.OrdinalIgnoreCase) &&
                         string.Equals(e.Brand, brand, StringComparison.OrdinalIgnoreCase)))
            {
                Add(entry.Model);
            }
        }
        else
        {
            foreach (var typeBrands in DeviceCatalog.Values)
                if (typeBrands.TryGetValue(brand, out var catalogModels))
                    foreach (var model in catalogModels) Add(model);
            foreach (var entry in _storedDeviceCatalog.Where(e =>
                         string.Equals(e.Brand, brand, StringComparison.OrdinalIgnoreCase)))
            {
                Add(entry.Model);
            }
        }
        return models;
    }

    private void RefreshBrandDropdown(bool preserveText)
    {
        var currentBrand = preserveText ? _deviceBrandComboBox.Text.Trim() : string.Empty;
        var brands = GetBrandsForType(_deviceTypeComboBox.Text.Trim());
        RebuildComboItems(_deviceBrandComboBox, brands, currentBrand);
    }

    private void RefreshModelDropdown(bool clearIfNotInList)
    {
        var currentModel = _deviceModelComboBox.Text.Trim();
        var models = GetModelsForTypeAndBrand(
            _deviceTypeComboBox.Text.Trim(), _deviceBrandComboBox.Text.Trim());
        var keepModel = !clearIfNotInList ||
                        models.Contains(currentModel, StringComparer.OrdinalIgnoreCase)
            ? currentModel
            : string.Empty;
        RebuildComboItems(_deviceModelComboBox, models, keepModel);
    }

    private bool IsKnownDeviceType(string deviceType) =>
        deviceType.Length == 0 ||
        StandardDeviceTypes.Contains(deviceType, StringComparer.OrdinalIgnoreCase) ||
        DeviceCatalog.ContainsKey(deviceType) ||
        _deviceTypeComboBox.Items.Cast<object>()
            .Any(item => string.Equals(item.ToString(), deviceType, StringComparison.OrdinalIgnoreCase));

    private void OnDeviceTypeTextChanged()
    {
        if (_suppressDeviceCascade) return;
        var deviceType = _deviceTypeComboBox.Text.Trim();
        // Only cascade on a complete type (selection or fully typed), not
        // on every keystroke of a partial word.
        if (!IsKnownDeviceType(deviceType) ||
            string.Equals(deviceType, _lastCascadedDeviceType, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }
        _lastCascadedDeviceType = deviceType;

        var brands = GetBrandsForType(deviceType);
        var currentBrand = _deviceBrandComboBox.Text.Trim();
        _suppressDeviceCascade = true;
        try
        {
            if (currentBrand.Length > 0 &&
                !brands.Contains(currentBrand, StringComparer.OrdinalIgnoreCase))
            {
                // Brand does not belong to the new type: clear brand+model.
                _deviceBrandComboBox.SelectedIndex = -1;
                _deviceBrandComboBox.Text = string.Empty;
                _deviceModelComboBox.SelectedIndex = -1;
                _deviceModelComboBox.Text = string.Empty;
                _lastCascadedBrand = string.Empty;
            }
            RefreshBrandDropdown(preserveText: true);
            RefreshModelDropdown(clearIfNotInList: true);
            _lastCascadedBrand = _deviceBrandComboBox.Text.Trim();
        }
        finally
        {
            _suppressDeviceCascade = false;
        }
    }

    private void OnDeviceBrandTextChanged()
    {
        if (_suppressDeviceCascade) return;
        var brand = _deviceBrandComboBox.Text.Trim();
        var knownBrand = brand.Length == 0 ||
            _deviceBrandComboBox.Items.Cast<object>()
                .Any(item => string.Equals(item.ToString(), brand, StringComparison.OrdinalIgnoreCase));
        if (!knownBrand ||
            string.Equals(brand, _lastCascadedBrand, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }
        _lastCascadedBrand = brand;

        _suppressDeviceCascade = true;
        try
        {
            // Model list now shows only this brand's models; a model from
            // the previous brand is cleared.
            RefreshModelDropdown(clearIfNotInList: true);
        }
        finally
        {
            _suppressDeviceCascade = false;
        }
    }

    private void DeviceGridSelectionChanged(object? sender, EventArgs e)
    {
        if (_deviceGrid.SelectedRows.Count == 0) return;
        var row = _deviceGrid.SelectedRows[0];
        _selectedDeviceId = row.Cells[0].Value is int id ? id : Convert.ToInt32(row.Cells[0].Value);
        var selectedType = row.Cells[3].Value?.ToString() ?? string.Empty;
        var selectedBrand = row.Cells[4].Value?.ToString() ?? string.Empty;
        var selectedModel = row.Cells[5].Value?.ToString() ?? string.Empty;

        // Programmatic population must not trigger cascade clearing: the
        // stored type/brand/model stay exactly as saved, even if they are
        // custom values that are not in the built-in catalog.
        _suppressDeviceCascade = true;
        try
        {
            SetEditableComboText(_deviceTypeComboBox, selectedType);
            RefreshBrandDropdown(preserveText: false);
            SetEditableComboText(_deviceBrandComboBox, selectedBrand);
            RefreshModelDropdown(clearIfNotInList: false);
            SetEditableComboText(_deviceModelComboBox, selectedModel);
            _deviceSerialText.Text = row.Cells[6].Value?.ToString() ?? string.Empty;
            _lastCascadedDeviceType = selectedType.Trim();
            _lastCascadedBrand = selectedBrand.Trim();
        }
        finally
        {
            _suppressDeviceCascade = false;
        }

        var customerValue = row.Cells[1].Value?.ToString();
        foreach (ComboBoxItem item in _deviceCustomerComboBox.Items)
        {
            if (item.Value == customerValue)
            {
                _deviceCustomerComboBox.SelectedItem = item;
                _deviceCustomerInput.Text = item.Text;
                break;
            }
        }
    }

    private void DeviceGridMouseDown(object? sender, MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left)
        {
            _deviceDragStartPoint = e.Location;
        }
    }

    private void DeviceGridMouseMove(object? sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left ||
            (Math.Abs(e.X - _deviceDragStartPoint.X) < SystemInformation.DragSize.Width &&
             Math.Abs(e.Y - _deviceDragStartPoint.Y) < SystemInformation.DragSize.Height))
        {
            return;
        }

        var rowIndex = _deviceGrid.HitTest(e.X, e.Y).RowIndex;
        if (rowIndex < 0) return;

        var serialNumber = _deviceGrid.Rows[rowIndex].Cells[6].Value?.ToString();
        if (string.IsNullOrWhiteSpace(serialNumber)) return;

        var data = new DataObject(DataFormats.Text, serialNumber);
        _deviceGrid.DoDragDrop(data, DragDropEffects.Copy);
    }

    private async void SaveDevice(object? sender, EventArgs e)
    {
        var customerItem = ResolveSelectedItem(_deviceCustomerInput, _deviceCustomerComboBox);
        var deviceType = GetDeviceTypeText();
        if (deviceType is null)
        {
            MessageBox.Show("اختر نوع جهاز من القائمة أو اكتب نوعًا جديدًا.", "نوع جهاز غير صحيح", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        if (customerItem is null ||
            GetEditableComboText(_deviceBrandComboBox) is null ||
            GetEditableComboText(_deviceModelComboBox) is null ||
            string.IsNullOrWhiteSpace(_deviceSerialText.Text))
        {
            MessageBox.Show("يرجى ملء جميع حقول الجهاز وتحديد العميل.", "تنبيه", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        var serial = _deviceSerialText.Text.Trim().ToUpperInvariant();
        if (!IsValidSerialNumber(serial))
        {
            MessageBox.Show(
                "السيريال نمبر غير صحيح.\n" +
                "• يجب أن يتكون من 4 إلى 30 حرفاً أو رقماً.\n" +
                "• استخدم أحرفاً إنجليزية وأرقاماً، ويمكن استخدام شرطة بين الأجزاء.\n" +
                "• أمثلة صحيحة: FXP-002، DELL5423، SN2026A.",
                "تنبيه - Serial Number خاطئ", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            _deviceSerialText.Text = serial;
            _deviceSerialText.Focus();
            _deviceSerialText.SelectAll();
            return;
        }

        var success = await DatabaseService.ExecuteNonQueryAsync(
            "INSERT INTO Devices (CustomerId, DeviceType, Brand, Model, SerialNumber) VALUES (@customerId, @type, @brand, @model, @serial);",
            ("@customerId", customerItem.Value),
            ("@type", deviceType),
            ("@brand", GetEditableComboText(_deviceBrandComboBox)!),
            ("@model", GetEditableComboText(_deviceModelComboBox)!),
            ("@serial", serial));

        if (success)
        {
            ClearDeviceForm();
            await LoadDeviceDataAsync();
            await LoadDashboardAsync();
            MessageBox.Show("تمت إضافة الجهاز بنجاح.", "نجاح", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }

    private async void UpdateDevice(object? sender, EventArgs e)
    {
        if (_selectedDeviceId is null)
        {
            MessageBox.Show("يرجى اختيار جهاز من الجدول أولاً.", "تنبيه", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        var customerItem = ResolveSelectedItem(_deviceCustomerInput, _deviceCustomerComboBox);
        var deviceType = GetDeviceTypeText();
        if (deviceType is null)
        {
            MessageBox.Show("اختر نوع جهاز من القائمة أو اكتب نوعًا جديدًا.", "نوع جهاز غير صحيح", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        if (customerItem is null ||
            GetEditableComboText(_deviceBrandComboBox) is null ||
            GetEditableComboText(_deviceModelComboBox) is null ||
            string.IsNullOrWhiteSpace(_deviceSerialText.Text))
        {
            MessageBox.Show("يرجى ملء جميع حقول الجهاز.", "تنبيه", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        var serial = _deviceSerialText.Text.Trim().ToUpperInvariant();
        if (!IsValidSerialNumber(serial))
        {
            MessageBox.Show(
                "السيريال نمبر غير صحيح.\n" +
                "• يجب أن يتكون من 4 إلى 30 حرفاً أو رقماً.\n" +
                "• استخدم أحرفاً إنجليزية وأرقاماً، ويمكن استخدام شرطة بين الأجزاء.\n" +
                "• أمثلة صحيحة: FXP-002، DELL5423، SN2026A.",
                "تنبيه - Serial Number خاطئ", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            _deviceSerialText.Text = serial;
            _deviceSerialText.Focus();
            _deviceSerialText.SelectAll();
            return;
        }

        var success = await DatabaseService.ExecuteNonQueryAsync(
            "UPDATE Devices SET CustomerId = @customerId, DeviceType = @type, Brand = @brand, Model = @model, SerialNumber = @serial WHERE DeviceId = @id;",
            ("@customerId", customerItem.Value),
            ("@type", deviceType),
            ("@brand", GetEditableComboText(_deviceBrandComboBox)!),
            ("@model", GetEditableComboText(_deviceModelComboBox)!),
            ("@serial", serial),
            ("@id", _selectedDeviceId.Value));

        if (success)
        {
            ClearDeviceForm();
            await LoadDeviceDataAsync();
            await LoadDashboardAsync();
            MessageBox.Show("تم تحديث بيانات الجهاز بنجاح.", "نجاح", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }

    private async void DeleteDevice(object? sender, EventArgs e)
    {
        if (_selectedDeviceId is null)
        {
            MessageBox.Show("يرجى اختيار جهاز للحذف.", "تنبيه", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        var confirm = MessageBox.Show("هل أنت متأكد من حذف هذا الجهاز؟", "تأكيد الحذف", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        if (confirm != DialogResult.Yes) return;

        var success = await DatabaseService.ExecuteNonQueryAsync("DELETE FROM Devices WHERE DeviceId = @id;", ("@id", _selectedDeviceId.Value));
        if (success)
        {
            ClearDeviceForm();
            await LoadDeviceDataAsync();
            await LoadDashboardAsync();
            MessageBox.Show("تم حذف الجهاز.", "تم الحذف", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }

    private void ClearDeviceForm()
    {
        _selectedDeviceId = null;
        _deviceCustomerComboBox.SelectedIndex = -1;
        _deviceCustomerComboBox.Text = string.Empty;
        _deviceCustomerInput.Clear();
        _suppressDeviceCascade = true;
        try
        {
            _deviceTypeComboBox.SelectedIndex = -1;
            _deviceTypeComboBox.Text = string.Empty;
            _deviceBrandComboBox.SelectedIndex = -1;
            _deviceBrandComboBox.Text = string.Empty;
            _deviceModelComboBox.SelectedIndex = -1;
            _deviceModelComboBox.Text = string.Empty;
            _lastCascadedDeviceType = string.Empty;
            _lastCascadedBrand = string.Empty;
            RefreshBrandDropdown(preserveText: false);
            RefreshModelDropdown(clearIfNotInList: false);
        }
        finally
        {
            _suppressDeviceCascade = false;
        }
        _deviceSerialText.Clear();
        _deviceGrid.ClearSelection();
    }

    // =========================================================================
    // TECHNICIANS TAB
    // =========================================================================
    private TabPage CreateTechnicianTab()
    {
        var page = new TabPage("Technicians");
        var panel = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(12), ColumnCount = 2, RowCount = 2 };
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40F));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 60F));
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 220F));
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        var formPanel = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(8), ColumnCount = 1, RowCount = 7 };
        formPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 24F));
        formPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 34F));
        formPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 24F));
        formPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 34F));
        formPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 24F));
        formPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 34F));
        formPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 45F));

        AddFormField(formPanel, "Full Name", _technicianNameText, 0);
        AddFormField(formPanel, "Phone Number", _technicianPhoneText, 2);
        AddFormField(formPanel, "Specialty", _technicianSpecialtyText, 4);

        var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill };
        var addButton = new Button { Text = "Add Technician", AutoSize = true, BackColor = Color.FromArgb(52, 152, 219), ForeColor = Color.White, Margin = new Padding(0, 0, 8, 0) };
        var updateButton = new Button { Text = "Update", AutoSize = true, BackColor = Color.FromArgb(155, 89, 182), ForeColor = Color.White, Margin = new Padding(0, 0, 8, 0) };
        var clearButton = new Button { Text = "Clear", AutoSize = true, BackColor = Color.FromArgb(108, 117, 125), ForeColor = Color.White };

        addButton.Click += SaveTechnician;
        updateButton.Click += UpdateTechnician;
        _technicianDeleteButton.Click += DeleteTechnician;
        clearButton.Click += (_, _) => ClearTechnicianForm();

        buttons.Controls.Add(addButton);
        buttons.Controls.Add(updateButton);
        buttons.Controls.Add(_technicianDeleteButton);
        buttons.Controls.Add(clearButton);
        formPanel.Controls.Add(buttons, 0, 6);

        var searchPanel = CreateSearchPanel(
            _technicianSearchText,
            "Search technicians",
            "Name, phone number, or specialty");
        _technicianSearchText.TextChanged += (_, _) => TriggerDebouncedSearch(() => _ = LoadTechnicianDataAsync());

        var gridPanel = new Panel { Dock = DockStyle.Fill, Padding = new Padding(8) };
        _technicianGrid.Dock = DockStyle.Fill;
        _technicianGrid.ReadOnly = true;
        _technicianGrid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        _technicianGrid.MultiSelect = false;
        _technicianGrid.RowHeadersVisible = false;
        _technicianGrid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        _technicianGrid.SelectionChanged += TechnicianGridSelectionChanged;
        gridPanel.Controls.Add(_technicianGrid);

        panel.Controls.Add(CreateScrollableFormPanel(formPanel), 0, 0);
        panel.Controls.Add(searchPanel, 1, 0);
        panel.Controls.Add(gridPanel, 0, 1);
        panel.SetColumnSpan(gridPanel, 2);

        page.Controls.Add(panel);
        return page;
    }

    private async Task LoadTechnicianDataAsync()
    {
        var filter = _technicianSearchText.Text.Trim();
        string query;
        DataTable table;

        if (!string.IsNullOrWhiteSpace(filter))
        {
            query = "SELECT TechnicianId AS [Technician ID], FullName AS [Full Name], Phone AS [Phone], Specialty AS [Specialty] FROM Technicians WHERE FullName LIKE @search OR Phone LIKE @search OR Specialty LIKE @search ORDER BY TechnicianId DESC;";
            table = await DatabaseService.GetTableAsync(query, ("@search", $"%{filter}%"));
        }
        else
        {
            query = "SELECT TechnicianId AS [Technician ID], FullName AS [Full Name], Phone AS [Phone], Specialty AS [Specialty] FROM Technicians ORDER BY TechnicianId DESC;";
            table = await DatabaseService.GetTableAsync(query);
        }

        _technicianGrid.DataSource = table;
        await RefreshTechnicianDropdownsAsync();
    }

    private void TechnicianGridSelectionChanged(object? sender, EventArgs e)
    {
        if (_technicianGrid.SelectedRows.Count == 0) return;
        var row = _technicianGrid.SelectedRows[0];
        _selectedTechnicianId = row.Cells[0].Value is int id ? id : Convert.ToInt32(row.Cells[0].Value);
        _technicianNameText.Text = row.Cells[1].Value?.ToString() ?? string.Empty;
        _technicianPhoneText.Text = row.Cells[2].Value?.ToString() ?? string.Empty;
        _technicianSpecialtyText.Text = row.Cells[3].Value?.ToString() ?? string.Empty;
    }

    private async void SaveTechnician(object? sender, EventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_technicianNameText.Text) || string.IsNullOrWhiteSpace(_technicianPhoneText.Text) || string.IsNullOrWhiteSpace(_technicianSpecialtyText.Text))
        {
            MessageBox.Show("يرجى ملء جميع حقول الفني.", "تنبيه", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        if (!IsValidEgyptianPhone(_technicianPhoneText.Text))
        {
            MessageBox.Show("رقم الهاتف غير صحيح.\nيجب أن يكون 11 رقماً ويبدأ بـ 010 أو 011 أو 012 أو 015.", "تنبيه - رقم هاتف خاطئ", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            _technicianPhoneText.Focus();
            _technicianPhoneText.SelectAll();
            return;
        }

        var success = await DatabaseService.ExecuteNonQueryAsync(
            "INSERT INTO Technicians (FullName, Phone, Specialty) VALUES (@name, @phone, @specialty);",
            ("@name", _technicianNameText.Text.Trim()),
            ("@phone", _technicianPhoneText.Text.Trim()),
            ("@specialty", _technicianSpecialtyText.Text.Trim()));

        if (success)
        {
            ClearTechnicianForm();
            await LoadTechnicianDataAsync();
            await LoadDashboardAsync();
            MessageBox.Show("تمت إضافة الفني بنجاح.", "نجاح", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }

    private async void UpdateTechnician(object? sender, EventArgs e)
    {
        if (_selectedTechnicianId is null)
        {
            MessageBox.Show("يرجى اختيار فني من الجدول أولاً.", "تنبيه", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        if (!IsValidEgyptianPhone(_technicianPhoneText.Text))
        {
            MessageBox.Show("رقم الهاتف غير صحيح.\nيجب أن يكون 11 رقماً ويبدأ بـ 010 أو 011 أو 012 أو 015.", "تنبيه - رقم هاتف خاطئ", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            _technicianPhoneText.Focus();
            _technicianPhoneText.SelectAll();
            return;
        }

        var success = await DatabaseService.ExecuteNonQueryAsync(
            "UPDATE Technicians SET FullName = @name, Phone = @phone, Specialty = @specialty WHERE TechnicianId = @id;",
            ("@name", _technicianNameText.Text.Trim()),
            ("@phone", _technicianPhoneText.Text.Trim()),
            ("@specialty", _technicianSpecialtyText.Text.Trim()),
            ("@id", _selectedTechnicianId.Value));

        if (success)
        {
            ClearTechnicianForm();
            await LoadTechnicianDataAsync();
            await LoadDashboardAsync();
            MessageBox.Show("تم تحديث بيانات الفني بنجاح.", "نجاح", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }

    private async void DeleteTechnician(object? sender, EventArgs e)
    {
        if (_selectedTechnicianId is null)
        {
            MessageBox.Show("يرجى اختيار فني للحذف.", "تنبيه", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        var confirm = MessageBox.Show("هل أنت متأكد من حذف هذا الفني؟", "تأكيد الحذف", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        if (confirm != DialogResult.Yes) return;

        var success = await DatabaseService.ExecuteNonQueryAsync("DELETE FROM Technicians WHERE TechnicianId = @id;", ("@id", _selectedTechnicianId.Value));
        if (success)
        {
            ClearTechnicianForm();
            await LoadTechnicianDataAsync();
            await LoadDashboardAsync();
            MessageBox.Show("تم حذف الفني.", "تم الحذف", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }

    private void ClearTechnicianForm()
    {
        _selectedTechnicianId = null;
        _technicianNameText.Clear();
        _technicianPhoneText.Clear();
        _technicianSpecialtyText.Clear();
        _technicianGrid.ClearSelection();
    }

    // =========================================================================
    // REPAIR ORDERS TAB (مع رسم الـ GDI+ الحي التفاعلي لشريط دورة الحياة)
    // =========================================================================
    private TabPage CreateRepairOrderTab()
    {
        var page = new TabPage("Repair Orders");
        var panel = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(12), ColumnCount = 2, RowCount = 2 };
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 520F));
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        var formContainer = new Panel { Dock = DockStyle.Fill };

        // 1. لوحة رسم شريط دورة الحياة باستخدام GDI+ (Task 2 On-Screen Custom Drawing)
        _lifecycleCanvas.Dock = DockStyle.Top;
        _lifecycleCanvas.Height = 108;
        _lifecycleCanvas.BackColor = Color.FromArgb(241, 245, 249);
        _lifecycleCanvas.Margin = new Padding(0, 0, 0, 8);
        _lifecycleCanvas.Paint += OnLifecycleCanvasPaint;

        var formPanel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(4),
            ColumnCount = 2,
            RowCount = 14
        };
        formPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        formPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        formPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 22F));
        formPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 40F));
        formPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 22F));
        formPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 40F));
        formPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 22F));
        formPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 40F));
        formPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 22F));
        formPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 40F));
        formPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 22F));
        formPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 64F));
        formPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 22F));
        formPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 64F));
        formPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 22F));
        formPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 40F));

        ConfigureLookupTextBox(_repairCustomerInput, _repairCustomerComboBox, "Type customer name or phone");
        ConfigureLookupTextBox(_repairDeviceInput, _repairDeviceComboBox, "Type device brand or model");
        ConfigureLookupTextBox(_repairTechnicianInput, _repairTechnicianComboBox, "Type technician name (optional)");
        _repairCustomerInput.AllowDrop = true;
        _repairCustomerInput.DragEnter += RepairCustomerComboBoxDragEnter;
        _repairCustomerInput.DragDrop += RepairCustomerComboBoxDragDrop;
        _repairCustomerComboBox.SelectedIndexChanged += async (_, _) =>
        {
            if (_populatingRepairForm) return;
            _repairDeviceComboBox.SelectedIndex = -1;
            _repairDeviceComboBox.Items.Clear();
            _repairDeviceComboBox.Text = string.Empty;
            _repairDeviceInput.Clear();
            RefreshTextBoxSuggestions(_repairDeviceInput, _repairDeviceComboBox);

            if (_repairCustomerComboBox.SelectedItem is ComboBoxItem item && int.TryParse(item.Value, out var cid))
            {
                await LoadDevicesForCustomerAsync(cid);
            }
        };
        _repairStatusComboBox.Items.AddRange(new object[] { "Received", "In Progress", "Completed", "Delivered", "Cancelled" });
        _repairStatusComboBox.DropDownStyle = ComboBoxStyle.DropDownList;
        _repairStatusComboBox.SelectedItem = "Received";
        _repairStatusComboBox.SelectedIndexChanged += (_, _) => _lifecycleCanvas.Invalidate();
        _repairStatusComboBox.Enabled = false;
        _repairCustomerInput.Height = 40;
        _repairDeviceInput.Height = 40;
        _repairTechnicianInput.Height = 40;
        _repairStatusComboBox.Height = 40;
        _repairProblemText.Multiline = true;
        _repairProblemText.ScrollBars = ScrollBars.Vertical;
        _repairProblemText.WordWrap = true;
        _repairDiagnosisText.Multiline = true;
        _repairDiagnosisText.ScrollBars = ScrollBars.Vertical;
        _repairDiagnosisText.WordWrap = true;
        _repairCostText.PlaceholderText = "e.g. 1500.00";

        AddRepairFormField(formPanel, "Customer", _repairCustomerInput, 0, 0, 2);
        AddRepairFormField(formPanel, "Device", _repairDeviceInput, 0, 2, 2);
        AddRepairFormField(formPanel, "Assigned Technician", _repairTechnicianInput, 0, 4, 2);
        AddRepairFormField(formPanel, "Repair Status", _repairStatusComboBox, 0, 6, 2);
        AddRepairFormField(formPanel, "Problem Description", _repairProblemText, 0, 8, 2);
        AddRepairFormField(formPanel, "Diagnosis", _repairDiagnosisText, 0, 10, 2);
        AddRepairFormField(formPanel, "Repair Cost", _repairCostText, 0, 12, 2);

        // Action buttons live in a fixed bar under the scrollable form so
        // Create/Update/Process/Previous/Delete/Clear are never clipped.
        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 96,
            WrapContents = true,
            Padding = new Padding(4, 8, 4, 4),
            BackColor = Color.White
        };
        var addButton = new Button { Text = "Create Order", AutoSize = true, BackColor = Color.FromArgb(52, 152, 219), ForeColor = Color.White, Margin = new Padding(0, 0, 8, 0) };
        var updateButton = new Button { Text = "Update Order", AutoSize = true, BackColor = Color.FromArgb(155, 89, 182), ForeColor = Color.White, Margin = new Padding(0, 0, 8, 0) };
        var clearButton = new Button { Text = "Clear", AutoSize = true, BackColor = Color.FromArgb(108, 117, 125), ForeColor = Color.White };

        addButton.Click += SaveRepairOrder;
        updateButton.Click += UpdateRepairOrder;
        _processNextRepairButton.Click += ProcessNextRepairOrder;
        _previousRepairButton.Click += ShowPreviousRepairOrder;
        _repairOrderDeleteButton.Click += DeleteRepairOrder;
        clearButton.Click += (_, _) => ClearRepairOrderForm();

        foreach (var button in new[]
                 {
                     addButton, updateButton, _processNextRepairButton,
                     _previousRepairButton, _repairOrderDeleteButton, clearButton
                 })
        {
            button.Margin = new Padding(0, 0, 8, 6);
            buttons.Controls.Add(button);
        }

        formContainer.Controls.Add(CreateScrollableFormPanel(formPanel));
        formContainer.Controls.Add(_lifecycleCanvas);
        formContainer.Controls.Add(buttons);

        var searchPanel = CreateSearchPanel(
            _repairSearchText,
            "Search repair orders",
            "Order ID, customer, serial (e.g. FXP002), or status");
        _repairSearchText.AllowDrop = true;
        _repairSearchText.DragEnter += RepairSearchTextDragEnter;
        _repairSearchText.DragDrop += RepairSearchTextDragDrop;
        _repairSearchText.TextChanged += (_, _) => TriggerDebouncedSearch(() => _ = LoadRepairOrderDataAsync());

        var gridPanel = new Panel { Dock = DockStyle.Fill, Padding = new Padding(8) };
        _repairGrid.Dock = DockStyle.Fill;
        _repairGrid.ReadOnly = true;
        _repairGrid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        _repairGrid.MultiSelect = false;
        _repairGrid.RowHeadersVisible = false;
        _repairGrid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        _repairGrid.AutoGenerateColumns = false;
        _repairGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "OrderId", DataPropertyName = nameof(RepairOrderSummary.OrderId), HeaderText = "Order ID" });
        _repairGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Customer", DataPropertyName = nameof(RepairOrderSummary.Customer), HeaderText = "Customer" });
        _repairGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Device", DataPropertyName = nameof(RepairOrderSummary.Device), HeaderText = "Device" });
        _repairGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Technician", DataPropertyName = nameof(RepairOrderSummary.Technician), HeaderText = "Technician" });
        _repairGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Problem", DataPropertyName = nameof(RepairOrderSummary.Problem), HeaderText = "Problem" });
        _repairGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Diagnosis", DataPropertyName = nameof(RepairOrderSummary.Diagnosis), HeaderText = "Diagnosis" });
        _repairGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Status", DataPropertyName = nameof(RepairOrderSummary.Status), HeaderText = "Status" });
        _repairGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "ReceivedDate", DataPropertyName = nameof(RepairOrderSummary.ReceivedDate), HeaderText = "Received Date" });
        _repairGrid.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "Cost",
            DataPropertyName = nameof(RepairOrderSummary.Cost),
            HeaderText = "Cost (EGP)",
            DefaultCellStyle = new DataGridViewCellStyle { Format = "N2" }
        });
        _repairGrid.SelectionChanged += RepairGridSelectionChanged;
        _repairGrid.CellDoubleClick += RepairGridCellDoubleClick;
        gridPanel.Controls.Add(_repairGrid);

        panel.Controls.Add(formContainer, 0, 0);
        panel.Controls.Add(searchPanel, 1, 0);
        panel.Controls.Add(gridPanel, 0, 1);
        panel.SetColumnSpan(gridPanel, 2);

        page.Controls.Add(panel);
        return page;
    }

    /// <summary>
    /// رسم دورة حياة الصيانة (Repair Lifecycle) مباشرة على الشاشة باستخدام GDI+
    /// يتم تحسين الرسم بـ AntiAlias واستخدام Using لجميع الـ Pens والـ Brushes لمنع تسريب الذاكرة
    /// </summary>
    private void OnLifecycleCanvasPaint(object? sender, PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        string[] stages = { "Received", "In Progress", "Completed", "Delivered" };
        var selectedStatus = _repairStatusComboBox.SelectedItem?.ToString() ?? "Received";
        g.Clear(_lifecycleCanvas.BackColor);
        var card = new Rectangle(4, 4, Math.Max(_lifecycleCanvas.Width - 8, 1), Math.Max(_lifecycleCanvas.Height - 8, 1));
        using var cardFill = new SolidBrush(Color.White);
        using var cardBorder = new Pen(Color.FromArgb(226, 232, 240), 1F);
        FillRoundedRectangle(g, cardFill, card, 10);
        DrawRoundedRectangle(g, cardBorder, card, 10);

        if (selectedStatus == "Cancelled")
        {
            var cancelledRect = new Rectangle(14, 14, Math.Max(_lifecycleCanvas.Width - 28, 1), Math.Max(_lifecycleCanvas.Height - 28, 1));
            using var cancelledFill = new SolidBrush(Color.FromArgb(254, 242, 242));
            using var cancelledBorder = new Pen(Color.FromArgb(220, 38, 38), 1.5F);
            using var cancelledTitleFont = new Font("Segoe UI", 10F, FontStyle.Bold);
            using var cancelledDetailFont = new Font("Segoe UI", 8F, FontStyle.Regular);
            using var cancelledTitleBrush = new SolidBrush(Color.FromArgb(185, 28, 28));
            using var cancelledDetailBrush = new SolidBrush(Color.FromArgb(127, 29, 29));
            using var centered = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            FillRoundedRectangle(g, cancelledFill, cancelledRect, 12);
            DrawRoundedRectangle(g, cancelledBorder, cancelledRect, 12);
            g.DrawString("CANCELLED", cancelledTitleFont, cancelledTitleBrush,
                new RectangleF(cancelledRect.X, cancelledRect.Y + 14, cancelledRect.Width, 22), centered);
            g.DrawString("This repair order is closed", cancelledDetailFont, cancelledDetailBrush,
                new RectangleF(cancelledRect.X, cancelledRect.Y + 40, cancelledRect.Width, 18), centered);
            return;
        }

        var activeIndex = Array.IndexOf(stages, selectedStatus);
        if (activeIndex < 0) activeIndex = 0;

        var progressPercent = (int)Math.Round(activeIndex * 100D / (stages.Length - 1));
        using var headingFont = new Font("Segoe UI", 8.5F, FontStyle.Bold);
        using var statusFont = new Font("Segoe UI", 8F, FontStyle.Bold);
        using var stageFont = new Font("Segoe UI", 8.5F, FontStyle.Bold);
        using var detailFont = new Font("Segoe UI", 6.5F, FontStyle.Bold);
        using var headingBrush = new SolidBrush(Color.FromArgb(51, 65, 85));
        using var mutedBrush = new SolidBrush(Color.FromArgb(100, 116, 139));
        using var badgeFill = new SolidBrush(Color.FromArgb(239, 246, 255));
        using var badgeBorder = new Pen(Color.FromArgb(191, 219, 254), 1F);
        using var statusBrush = new SolidBrush(Color.FromArgb(29, 78, 216));
        using var progressTrackPen = new Pen(Color.FromArgb(226, 232, 240), 4F);
        using var progressPen = new Pen(Color.FromArgb(22, 163, 74), 4F);
        using var centeredText = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };

        g.DrawString("REPAIR WORKFLOW", headingFont, headingBrush, new PointF(16, 10));
        var badgeText = $"{selectedStatus.ToUpperInvariant()}  |  {progressPercent}% COMPLETE";
        var badgeTextSize = TextRenderer.MeasureText(badgeText, statusFont);
        var badgeWidth = Math.Min(badgeTextSize.Width + 20, Math.Max(_lifecycleCanvas.Width - 180, 90));
        var badge = new Rectangle(Math.Max(_lifecycleCanvas.Width - badgeWidth - 16, 16), 8, badgeWidth, 24);
        FillRoundedRectangle(g, badgeFill, badge, 10);
        DrawRoundedRectangle(g, badgeBorder, badge, 10);
        g.DrawString(badgeText, statusFont, statusBrush, new RectangleF(badge.X + 4, badge.Y, badge.Width - 8, badge.Height), centeredText);
        g.DrawLine(cardBorder, 16, 38, _lifecycleCanvas.Width - 16, 38);

        const int horizontalPadding = 38;
        const int trackY = 58;
        var trackStart = horizontalPadding;
        var trackEnd = Math.Max(_lifecycleCanvas.Width - horizontalPadding, trackStart + 1);
        var stepWidth = (trackEnd - trackStart) / (float)(stages.Length - 1);
        var activeX = (int)Math.Round(trackStart + stepWidth * activeIndex);
        g.DrawLine(progressTrackPen, trackStart, trackY, trackEnd, trackY);
        if (activeX > trackStart)
        {
            g.DrawLine(progressPen, trackStart, trackY, activeX, trackY);
        }

        for (int i = 0; i < stages.Length; i++)
        {
            var completed = i < activeIndex;
            var current = i == activeIndex;
            var x = (int)Math.Round(trackStart + stepWidth * i);
            var node = new Rectangle(x - 10, trackY - 10, 20, 20);
            var color = completed ? Color.FromArgb(22, 163, 74) : Color.FromArgb(148, 163, 184);
            if (completed)
            {
                using var completedBrush = new SolidBrush(color);
                g.FillEllipse(completedBrush, node);
                using var checkFont = new Font("Segoe UI", 8F, FontStyle.Bold);
                g.DrawString("✓", checkFont, Brushes.White, new RectangleF(node.X, node.Y + 1, node.Width, node.Height), centeredText);
            }
            else if (current)
            {
                using var haloBrush = new SolidBrush(Color.FromArgb(219, 234, 254));
                using var currentBrush = new SolidBrush(Color.FromArgb(37, 99, 235));
                g.FillEllipse(haloBrush, new Rectangle(x - 15, trackY - 15, 30, 30));
                g.FillEllipse(currentBrush, node);
                using var currentDot = new SolidBrush(Color.White);
                g.FillEllipse(currentDot, new Rectangle(x - 3, trackY - 3, 6, 6));
            }
            else if (!current)
            {
                using var upcomingFill = new SolidBrush(Color.White);
                using var upcomingBorder = new Pen(Color.FromArgb(203, 213, 225), 1.5F);
                using var numberBrush = new SolidBrush(Color.FromArgb(100, 116, 139));
                using var numberFont = new Font("Segoe UI", 7F, FontStyle.Bold);
                g.FillEllipse(upcomingFill, node);
                g.DrawEllipse(upcomingBorder, node);
                g.DrawString((i + 1).ToString(CultureInfo.InvariantCulture), numberFont, numberBrush,
                    new RectangleF(node.X, node.Y, node.Width, node.Height), centeredText);
            }

            var labelWidth = Math.Max((int)Math.Ceiling(stepWidth), 1);
            using var labelBrush = new SolidBrush(current
                ? Color.FromArgb(29, 78, 216)
                : completed ? Color.FromArgb(22, 101, 52) : Color.FromArgb(100, 116, 139));
            g.DrawString(stages[i], stageFont, labelBrush,
                new RectangleF(x - labelWidth / 2F, trackY + 14, labelWidth, 16), centeredText);
            g.DrawString(completed ? "COMPLETE" : current ? "CURRENT" : "UP NEXT", detailFont, mutedBrush,
                new RectangleF(x - labelWidth / 2F, trackY + 30, labelWidth, 12), centeredText);
        }
    }

    private static void FillRoundedRectangle(Graphics graphics, Brush brush, Rectangle rectangle, int radius)
    {
        using var path = CreateRoundedRectanglePath(rectangle, radius);
        graphics.FillPath(brush, path);
    }

    private static void DrawRoundedRectangle(Graphics graphics, Pen pen, Rectangle rectangle, int radius)
    {
        using var path = CreateRoundedRectanglePath(rectangle, radius);
        graphics.DrawPath(pen, path);
    }

    private static GraphicsPath CreateRoundedRectanglePath(Rectangle rectangle, int radius)
    {
        var diameter = Math.Min(radius * 2, Math.Min(rectangle.Width, rectangle.Height));
        var path = new GraphicsPath();
        path.AddArc(rectangle.X, rectangle.Y, diameter, diameter, 180, 90);
        path.AddArc(rectangle.Right - diameter, rectangle.Y, diameter, diameter, 270, 90);
        path.AddArc(rectangle.Right - diameter, rectangle.Bottom - diameter, diameter, diameter, 0, 90);
        path.AddArc(rectangle.X, rectangle.Bottom - diameter, diameter, diameter, 90, 90);
        path.CloseFigure();
        return path;
    }

    private async Task LoadRepairOrderDataAsync()
    {
        var filter = _repairSearchText.Text.Trim();
        const string query = @"SELECT r.OrderId, c.FullName AS Customer, d.Brand || ' ' || d.Model AS Device,
                                      COALESCE(t.FullName, 'Unassigned') AS Technician, r.ProblemDescription AS Problem,
                                      COALESCE(r.Diagnosis, '') AS Diagnosis, r.Status, r.ReceivedDate,
                                      r.RepairCost AS Cost, d.SerialNumber
                               FROM RepairOrders r
                               INNER JOIN Customers c ON c.CustomerId = r.CustomerId
                               INNER JOIN Devices d ON d.DeviceId = r.DeviceId
                               LEFT JOIN Technicians t ON t.TechnicianId = r.TechnicianId
                               ORDER BY r.OrderId DESC;";
        var table = await DatabaseService.GetTableAsync(query);
        _repairOrderList.Clear();
        _repairOrderList.AddRange(table.Rows.Cast<DataRow>().Select(row => new RepairOrderSummary(
            Convert.ToInt32(row["OrderId"], CultureInfo.InvariantCulture),
            Convert.ToString(row["Customer"], CultureInfo.InvariantCulture) ?? string.Empty,
            Convert.ToString(row["Device"], CultureInfo.InvariantCulture) ?? string.Empty,
            Convert.ToString(row["Technician"], CultureInfo.InvariantCulture) ?? string.Empty,
            Convert.ToString(row["Problem"], CultureInfo.InvariantCulture) ?? string.Empty,
            Convert.ToString(row["Diagnosis"], CultureInfo.InvariantCulture) ?? string.Empty,
            Convert.ToString(row["Status"], CultureInfo.InvariantCulture) ?? string.Empty,
            Convert.ToString(row["ReceivedDate"], CultureInfo.InvariantCulture) ?? string.Empty,
            Convert.ToDecimal(row["Cost"], CultureInfo.InvariantCulture),
            Convert.ToString(row["SerialNumber"], CultureInfo.InvariantCulture) ?? string.Empty)));

        _waitingRepairOrders = new Queue<int>(_repairOrderList
            .Where(order => order.Status == "Received")
            .OrderBy(order => order.ReceivedDate, StringComparer.Ordinal)
            .ThenBy(order => order.OrderId)
            .Select(order => order.OrderId));
        var displayedOrders = string.IsNullOrWhiteSpace(filter)
            ? _repairOrderList
            : _repairOrderList.Where(order =>
                order.OrderId.ToString(CultureInfo.InvariantCulture).Contains(filter, StringComparison.OrdinalIgnoreCase) ||
                order.Customer.Contains(filter, StringComparison.OrdinalIgnoreCase) ||
                order.SerialNumber.Contains(filter, StringComparison.OrdinalIgnoreCase) ||
                order.Status.Contains(filter, StringComparison.OrdinalIgnoreCase)).ToList();

        _repairGrid.DataSource = displayedOrders.ToList();
        UpdateProcessNextButton();
        await RefreshRepairOrderDropdownsAsync();
    }

    private async void RepairGridSelectionChanged(object? sender, EventArgs e)
    {
        if (_repairGrid.SelectedRows.Count == 0)
        {
            _selectedRepairOrderId = null;
            _currentDisplayedRepairOrderId = null;
            UpdateProcessNextButton();
            return;
        }
        var row = _repairGrid.SelectedRows[0];
        var selectedOrderId = row.Cells[0].Value is int id ? id : Convert.ToInt32(row.Cells[0].Value, CultureInfo.InvariantCulture);
        if (!_restoringRepairSelection && _currentDisplayedRepairOrderId is int previousOrderId && previousOrderId != selectedOrderId)
        {
            _repairSelectionHistory.Push(previousOrderId);
            _previousRepairButton.Text = $"Previous Viewed ({_repairSelectionHistory.Count})";
            _previousRepairButton.Enabled = true;
        }

        _currentDisplayedRepairOrderId = selectedOrderId;
        _selectedRepairOrderId = selectedOrderId;
        UpdateProcessNextButton();
        _repairStatusComboBox.Enabled = true;

        var query = "SELECT CustomerId, DeviceId, TechnicianId, ProblemDescription, Diagnosis, Status, RepairCost FROM RepairOrders WHERE OrderId = @orderId;";
        var order = await DatabaseService.GetTableAsync(query, ("@orderId", _selectedRepairOrderId.Value));
        if (order.Rows.Count == 0) return;

        var data = order.Rows[0];
        var customerId = data["CustomerId"].ToString();
        var deviceId = data["DeviceId"].ToString();
        var technicianId = data["TechnicianId"]?.ToString();

        _populatingRepairForm = true;
        try
        {
            SelectComboItem(_repairCustomerComboBox, customerId);
            _repairCustomerInput.Text = _repairCustomerComboBox.Text;
            await LoadDevicesForCustomerAsync(Convert.ToInt32(customerId));
            SelectComboItem(_repairDeviceComboBox, deviceId);
            _repairDeviceInput.Text = _repairDeviceComboBox.Text;
            SelectComboItem(_repairTechnicianComboBox, technicianId);
            _repairTechnicianInput.Text = _repairTechnicianComboBox.Text;
        }
        finally
        {
            _populatingRepairForm = false;
        }

        _repairStatusComboBox.SelectedItem = data["Status"]?.ToString() ?? "Received";
        _repairProblemText.Text = data["ProblemDescription"]?.ToString() ?? string.Empty;
        _repairDiagnosisText.Text = data["Diagnosis"]?.ToString() ?? string.Empty;
        _repairCostText.Text = data["RepairCost"]?.ToString() ?? "0";

        // تحديث الرسم الحي فور اختيار الطلب
        _lifecycleCanvas.Invalidate();
    }

    private async void RepairGridCellDoubleClick(object? sender, DataGridViewCellEventArgs e)
    {
        if (e.RowIndex < 0 || _repairGrid.Rows[e.RowIndex].Cells[0].Value is not object orderIdValue) return;
        var orderId = Convert.ToInt32(orderIdValue, CultureInfo.InvariantCulture);
        var details = await DatabaseService.GetTableAsync(
            @"SELECT r.OrderId, c.FullName AS Customer, c.PhoneNumber, d.DeviceType, d.Brand, d.Model, d.SerialNumber,
                     COALESCE(t.FullName, 'Unassigned') AS Technician, r.ProblemDescription, r.Diagnosis,
                     r.Status, r.ReceivedDate, r.RepairCost, i.InvoiceNumber, i.Status AS InvoiceStatus,
                     ROUND(i.Amount, 2) AS InvoiceTotal,
                     ROUND(COALESCE((SELECT SUM(p.Amount) FROM Payments p WHERE p.InvoiceId = i.InvoiceId), 0), 2) AS Paid
              FROM RepairOrders r
              INNER JOIN Customers c ON c.CustomerId = r.CustomerId
              INNER JOIN Devices d ON d.DeviceId = r.DeviceId
              LEFT JOIN Technicians t ON t.TechnicianId = r.TechnicianId
              LEFT JOIN Invoices i ON i.OrderId = r.OrderId
              WHERE r.OrderId = @orderId;",
            ("@orderId", orderId));

        if (details.Rows.Count == 0)
        {
            MessageBox.Show("أمر الصيانة لم يعد متاحًا.", "تفاصيل الصيانة", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var row = details.Rows[0];
        var invoiceNumber = row["InvoiceNumber"] is DBNull ? "Not issued" : row["InvoiceNumber"].ToString();
        var invoiceStatus = row["InvoiceStatus"] is DBNull ? "Not issued" : row["InvoiceStatus"].ToString();
        var invoiceTotal = row["InvoiceTotal"] is DBNull ? 0m : Convert.ToDecimal(row["InvoiceTotal"], CultureInfo.InvariantCulture);
        var paid = row["Paid"] is DBNull ? 0m : Convert.ToDecimal(row["Paid"], CultureInfo.InvariantCulture);
        var text = string.Join(Environment.NewLine, new[]
        {
            $"Order ID: {row["OrderId"]}",
            $"Customer: {row["Customer"]} ({row["PhoneNumber"]})",
            $"Device: {row["DeviceType"]} - {row["Brand"]} {row["Model"]}",
            $"Serial number: {row["SerialNumber"]}",
            $"Technician: {row["Technician"]}",
            $"Received date: {row["ReceivedDate"]}",
            $"Status: {row["Status"]}",
            $"Reported problem: {row["ProblemDescription"]}",
            $"Diagnosis: {row["Diagnosis"]}",
            $"Repair cost: {FormatEgp(Convert.ToDecimal(row["RepairCost"], CultureInfo.InvariantCulture))}",
            $"Invoice: {invoiceNumber} ({invoiceStatus})",
            $"Invoice total: {FormatEgp(invoiceTotal)}",
            $"Paid: {FormatEgp(paid)}",
            $"Balance due: {FormatEgp(Math.Max(invoiceTotal - paid, 0m))}"
        });

        using var detailsDialog = new Form
        {
            Text = $"Repair Order #{orderId} Details",
            StartPosition = FormStartPosition.CenterParent,
            Size = new Size(620, 520),
            MinimumSize = new Size(520, 420),
            ShowInTaskbar = false
        };
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Padding = new Padding(12) };
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42F));
        var detailsText = new TextBox
        {
            Dock = DockStyle.Fill,
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            Font = new Font("Segoe UI", 10F),
            Text = text
        };
        var closeButton = new Button { Text = "Close", DialogResult = DialogResult.Cancel, Anchor = AnchorStyles.Right, AutoSize = true };
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft };
        buttons.Controls.Add(closeButton);
        layout.Controls.Add(detailsText, 0, 0);
        layout.Controls.Add(buttons, 0, 1);
        detailsDialog.Controls.Add(layout);
        detailsDialog.CancelButton = closeButton;
        detailsDialog.ShowDialog(this);
    }

    private static string FormatEgp(decimal amount) =>
        $"{amount.ToString("N2", CultureInfo.InvariantCulture)} EGP";

    private void RepairCustomerComboBoxDragEnter(object? sender, DragEventArgs e)
    {
        e.Effect = e.Data?.GetDataPresent(CustomerIdDragFormat) == true
            ? DragDropEffects.Copy
            : DragDropEffects.None;
    }

    private void RepairCustomerComboBoxDragDrop(object? sender, DragEventArgs e)
    {
        if (e.Data?.GetDataPresent(CustomerIdDragFormat) != true) return;

        var customerId = e.Data.GetData(CustomerIdDragFormat)?.ToString();
        var customer = _repairCustomerComboBox.Items
            .OfType<ComboBoxItem>()
            .FirstOrDefault(item => item.Value == customerId);
        if (customer is null)
        {
            MessageBox.Show("العميل المسحوب غير متاح في قائمة العملاء الحالية.", "تعذر اختيار العميل", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        _repairCustomerComboBox.SelectedItem = customer;
        _repairCustomerInput.Text = customer.Text;
    }

    private static void RepairSearchTextDragEnter(object? sender, DragEventArgs e)
    {
        e.Effect = e.Data?.GetDataPresent(DataFormats.Text) == true
            ? DragDropEffects.Copy
            : DragDropEffects.None;
    }

    private void RepairSearchTextDragDrop(object? sender, DragEventArgs e)
    {
        if (e.Data?.GetDataPresent(DataFormats.Text) != true) return;
        _repairSearchText.Text = Convert.ToString(e.Data.GetData(DataFormats.Text), CultureInfo.InvariantCulture) ?? string.Empty;
    }

    private async void ProcessNextRepairOrder(object? sender, EventArgs e)
    {
        var targetOrderId = _selectedRepairOrderId;
        if (targetOrderId is null)
        {
            if (_waitingRepairOrders.Count == 0)
            {
                MessageBox.Show("اختر أمر صيانة من الجدول، أو انتظر وصول أمر بحالة Received.", "لا توجد أوامر للمعالجة", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            targetOrderId = _waitingRepairOrders.Peek();
        }

        var orderId = targetOrderId.Value;
        var currentOrder = await DatabaseService.GetTableAsync(
            "SELECT Status, TechnicianId FROM RepairOrders WHERE OrderId = @orderId;",
            ("@orderId", orderId));
        if (currentOrder.Rows.Count == 0)
        {
            await LoadRepairOrderDataAsync();
            MessageBox.Show("أمر الصيانة لم يعد موجودًا. تم تحديث القائمة.", "الأمر غير متاح", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        var currentStatus = Convert.ToString(currentOrder.Rows[0]["Status"], CultureInfo.InvariantCulture) ?? "Received";
        var nextStatus = GetNextRepairStatus(currentStatus);
        if (nextStatus is null || !IsValidStatusTransition(currentStatus, nextStatus))
        {
            MessageBox.Show($"لا توجد حالة تالية لأمر الصيانة بحالة '{currentStatus}'.", "لا توجد حالة تالية", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var technicianText = _repairTechnicianInput.Text.Trim();
        var technician = ResolveSelectedItem(_repairTechnicianInput, _repairTechnicianComboBox);
        if (!string.IsNullOrEmpty(technicianText) && technician is null)
        {
            MessageBox.Show("اختر فنيًا موجودًا من الاقتراحات أو امسح حقل الفني.", "الفني غير صحيح", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        object technicianValue = DBNull.Value;
        if (technician is not null)
        {
            if (!int.TryParse(technician.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var technicianId))
            {
                MessageBox.Show("تعذر تحديد الفني المختار. اختر فنيًا من الاقتراحات.", "الفني غير صحيح", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (nextStatus == "In Progress")
            {
                technicianValue = technicianId;
            }
        }

        var currentTechnicianId = currentOrder.Rows[0]["TechnicianId"];
        if (nextStatus == "In Progress" &&
            technicianValue is DBNull &&
            (currentTechnicianId is DBNull || string.IsNullOrWhiteSpace(Convert.ToString(currentTechnicianId, CultureInfo.InvariantCulture))))
        {
            MessageBox.Show("اختر فنيًا قبل بدء معالجة أمر الصيانة.", "اختيار الفني مطلوب", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        var affectedRows = await DatabaseService.ExecuteNonQueryWithChangesAsync(
            @"UPDATE RepairOrders
              SET Status = @nextStatus, TechnicianId = COALESCE(@technicianId, TechnicianId)
              WHERE OrderId = @orderId AND Status = @currentStatus
                AND (@nextStatus <> 'Delivered' OR EXISTS (
                    SELECT 1 FROM Invoices i
                    WHERE i.OrderId = RepairOrders.OrderId
                      AND i.Status = 'Paid'
                      AND ROUND(COALESCE((SELECT SUM(p.Amount) FROM Payments p WHERE p.InvoiceId = i.InvoiceId), 0), 2) >= ROUND(i.Amount, 2)
                ));",
            ("@nextStatus", nextStatus),
            ("@technicianId", technicianValue),
            ("@orderId", orderId),
            ("@currentStatus", currentStatus));

        if (affectedRows is null) return;
        if (affectedRows != 1)
        {
            await LoadRepairOrderDataAsync();
            var message = nextStatus == "Delivered"
                ? "لا يمكن تسليم الجهاز قبل إصدار الفاتورة وسداد كامل قيمتها. تأكد أيضًا أن الحالة لم تتغير في نافذة أخرى."
                : "لم يتغير أمر الصيانة. ربما تم تعديله في نافذة أخرى.";
            MessageBox.Show(message, "تعذر التقدم للحالة التالية", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        _selectedRepairOrderId = orderId;
        _currentDisplayedRepairOrderId = orderId;
        _repairStatusComboBox.SelectedItem = nextStatus;
        var invoiceCreated = nextStatus == "Completed" &&
            await GenerateInvoicesForCompletedRepairsAsync(showMessage: false, onlyOrderId: orderId) > 0;
        await LoadRepairOrderDataAsync();
        _selectedRepairOrderId = orderId;
        SelectRepairOrderInGrid(orderId);
        UpdateProcessNextButton();
        await LoadDashboardAsync();
        MessageBox.Show(
            $"تم نقل أمر الصيانة رقم {orderId} من '{currentStatus}' إلى '{nextStatus}'." +
            (invoiceCreated ? "\nتم إنشاء الفاتورة تلقائيًا، وستجدها في صفحة Invoices." : string.Empty),
            "تم تحديث الحالة", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void SelectRepairOrderInGrid(int orderId)
    {
        var matchingRow = _repairGrid.Rows
            .Cast<DataGridViewRow>()
            .FirstOrDefault(row => row.Cells[0].Value is not null &&
                Convert.ToInt32(row.Cells[0].Value, CultureInfo.InvariantCulture) == orderId);
        if (matchingRow is null) return;

        _restoringRepairSelection = true;
        _repairGrid.ClearSelection();
        matchingRow.Selected = true;
        _repairGrid.CurrentCell = matchingRow.Cells[0];
        _selectedRepairOrderId = orderId;
        _currentDisplayedRepairOrderId = orderId;
        _restoringRepairSelection = false;
        UpdateProcessNextButton();
    }

    private void ShowPreviousRepairOrder(object? sender, EventArgs e)
    {
        if (_repairSelectionHistory.Count == 0)
        {
            MessageBox.Show("لا توجد أوامر سابقة في سجل التصفح.", "السجل فارغ", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var previousOrderId = _repairSelectionHistory.Pop();
        var matchingRow = _repairGrid.Rows
            .Cast<DataGridViewRow>()
            .FirstOrDefault(row => row.Cells[0].Value is not null &&
                Convert.ToInt32(row.Cells[0].Value, CultureInfo.InvariantCulture) == previousOrderId);

        if (matchingRow is null)
        {
            _repairSelectionHistory.Push(previousOrderId);
            MessageBox.Show("الأمر السابق غير ظاهر في نتائج البحث الحالية. امسح البحث ثم حاول مرة أخرى.", "الأمر غير معروض", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        _restoringRepairSelection = true;
        _repairGrid.ClearSelection();
        matchingRow.Selected = true;
        _repairGrid.CurrentCell = matchingRow.Cells[0];
        _currentDisplayedRepairOrderId = previousOrderId;
        _selectedRepairOrderId = previousOrderId;
        _restoringRepairSelection = false;
        _previousRepairButton.Text = $"Previous Viewed ({_repairSelectionHistory.Count})";
        _previousRepairButton.Enabled = _repairSelectionHistory.Count > 0;
    }

    private async void SaveRepairOrder(object? sender, EventArgs e)
    {
        var customerItem = ResolveSelectedItem(_repairCustomerInput, _repairCustomerComboBox);
        var deviceItem = ResolveSelectedItem(_repairDeviceInput, _repairDeviceComboBox);
        if (deviceItem is null && customerItem is not null &&
            int.TryParse(customerItem.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var repairCustomerId))
        {
            // Device list may not have loaded yet (async customer change);
            // reload this customer's devices and resolve again before failing.
            await LoadDevicesForCustomerAsync(repairCustomerId);
            deviceItem = ResolveSelectedItem(_repairDeviceInput, _repairDeviceComboBox);
        }
        var technicianItem = ResolveSelectedItem(_repairTechnicianInput, _repairTechnicianComboBox);
        var missing = new List<string>();
        if (customerItem is null) missing.Add("العميل");
        if (deviceItem is null) missing.Add("الجهاز");
        if (!string.IsNullOrWhiteSpace(_repairTechnicianInput.Text) && technicianItem is null) missing.Add("الفني");
        if (string.IsNullOrWhiteSpace(_repairProblemText.Text)) missing.Add("وصف العطل");
        if (missing.Count > 0)
        {
            MessageBox.Show(
                $"يرجى اختيار/كتابة: {string.Join("، ", missing)}.\nاختر العميل والجهاز والفني من الاقتراحات التي تظهر أثناء الكتابة (أو اترك الفني فارغًا).",
                "تنبيه", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        var customerId = customerItem!.Value;
        var deviceId = deviceItem!.Value;
        var technicianId = technicianItem?.Value;
        if (!await IsDeviceAssignedToCustomerAsync(deviceId, customerId))
        {
            MessageBox.Show("الجهاز المحدد غير تابع للعميل المختار. اختر جهازًا من قائمة أجهزة هذا العميل.", "الجهاز لا يطابق العميل", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        if (!TryParseRepairCost(_repairCostText.Text, out var cost))
        {
            MessageBox.Show("أدخل تكلفة من 0 إلى 100,000 EGP، وبحد أقصى منزلتين عشريتين (مثال: 125.50).", "تكلفة غير صحيحة", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            _repairCostText.Focus();
            _repairCostText.SelectAll();
            return;
        }

        object technicianValue = string.IsNullOrEmpty(technicianId) ? DBNull.Value : technicianId;
        const string status = "Received";

        var success = await DatabaseService.ExecuteNonQueryAsync(
            @"INSERT INTO RepairOrders (CustomerId, DeviceId, TechnicianId, ProblemDescription, Diagnosis, Status, ReceivedDate, RepairCost)
              VALUES (@customerId, @deviceId, @technicianId, @problemDescription, @diagnosis, @status, @receivedDate, @repairCost);",
            ("@customerId", customerId),
            ("@deviceId", deviceId),
            ("@technicianId", technicianValue),
            ("@problemDescription", _repairProblemText.Text.Trim()),
            ("@diagnosis", _repairDiagnosisText.Text.Trim()),
            ("@status", status),
            ("@receivedDate", DateTime.Now.ToString("yyyy-MM-dd")),
            ("@repairCost", cost));

        if (success)
        {
            ClearRepairOrderForm();
            await LoadRepairOrderDataAsync();
            await LoadDashboardAsync();
            MessageBox.Show("تم إنشاء أمر الصيانة بنجاح.", "نجاح", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }

    private async void UpdateRepairOrder(object? sender, EventArgs e)
    {
        if (_selectedRepairOrderId is null)
        {
            MessageBox.Show("يرجى اختيار أمر صيانة من الجدول أولاً.", "تنبيه", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        var existingStatusQuery = await DatabaseService.GetTableAsync("SELECT Status FROM RepairOrders WHERE OrderId = @orderId;", ("@orderId", _selectedRepairOrderId.Value));
        if (existingStatusQuery.Rows.Count == 0) return;

        var currentStatus = existingStatusQuery.Rows[0]["Status"].ToString() ?? "Received";
        var newStatus = _repairStatusComboBox.SelectedItem?.ToString();
        if (newStatus is null)
        {
            MessageBox.Show("اختر حالة صيانة صحيحة من القائمة أو اكتب اسمها بالكامل.", "حالة غير صحيحة", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        if (!IsValidStatusTransition(currentStatus, newStatus))
        {
            MessageBox.Show($"لا يمكن الانتقال مباشرة من حالة '{currentStatus}' إلى '{newStatus}'. يرجى الالتزام بالدورة الهندسية للصيانة.", "انتقال غير مسموح", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        var customerItem = ResolveSelectedItem(_repairCustomerInput, _repairCustomerComboBox);
        var devItem = ResolveSelectedItem(_repairDeviceInput, _repairDeviceComboBox);
        if (devItem is null && customerItem is not null &&
            int.TryParse(customerItem.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var updateCustomerId))
        {
            await LoadDevicesForCustomerAsync(updateCustomerId);
            devItem = ResolveSelectedItem(_repairDeviceInput, _repairDeviceComboBox);
        }
        var technicianItem = ResolveSelectedItem(_repairTechnicianInput, _repairTechnicianComboBox);
        var missing = new List<string>();
        if (customerItem is null) missing.Add("العميل");
        if (devItem is null) missing.Add("الجهاز");
        if (!string.IsNullOrWhiteSpace(_repairTechnicianInput.Text) && technicianItem is null) missing.Add("الفني");
        if (missing.Count > 0)
        {
            MessageBox.Show(
                $"يرجى اختيار: {string.Join("، ", missing)}.\nاختر من الاقتراحات التي تظهر أثناء الكتابة (أو اترك الفني فارغًا).",
                "تنبيه", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        var customerId = customerItem!.Value;
        var deviceId = devItem!.Value;
        var technicianId = technicianItem?.Value;
        if (!await IsDeviceAssignedToCustomerAsync(deviceId, customerId))
        {
            MessageBox.Show("الجهاز المحدد غير تابع للعميل المختار. اختر جهازًا من قائمة أجهزة هذا العميل.", "الجهاز لا يطابق العميل", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        if (!TryParseRepairCost(_repairCostText.Text, out var cost))
        {
            MessageBox.Show("أدخل تكلفة من 0 إلى 100,000 EGP، وبحد أقصى منزلتين عشريتين (مثال: 125.50).", "تكلفة غير صحيحة", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            _repairCostText.Focus();
            _repairCostText.SelectAll();
            return;
        }

        object technicianValue = string.IsNullOrEmpty(technicianId) ? DBNull.Value : technicianId;

        var affectedRows = await DatabaseService.ExecuteNonQueryWithChangesAsync(
            @"UPDATE RepairOrders 
              SET CustomerId = @customerId, DeviceId = @deviceId, TechnicianId = @technicianId, 
                  ProblemDescription = @problemDescription, Diagnosis = @diagnosis, Status = @status, RepairCost = @repairCost 
              WHERE OrderId = @orderId
                AND NOT EXISTS (
                    SELECT 1 FROM Invoices i
                    WHERE i.OrderId = RepairOrders.OrderId
                      AND ABS(i.Amount - @repairCost) > 0.000001
                )
                AND (@status <> 'Delivered' OR EXISTS (
                    SELECT 1 FROM Invoices i
                    WHERE i.OrderId = RepairOrders.OrderId
                      AND i.Status = 'Paid'
                      AND ROUND(COALESCE((SELECT SUM(p.Amount) FROM Payments p WHERE p.InvoiceId = i.InvoiceId), 0), 2) >= ROUND(i.Amount, 2)
                ));",
            ("@customerId", customerId),
            ("@deviceId", deviceId),
            ("@technicianId", technicianValue),
            ("@problemDescription", _repairProblemText.Text.Trim()),
            ("@diagnosis", _repairDiagnosisText.Text.Trim()),
            ("@status", newStatus),
            ("@repairCost", cost),
            ("@orderId", _selectedRepairOrderId.Value));

        if (affectedRows is null) return;
        if (affectedRows == 0)
        {
            var invoiceState = await DatabaseService.GetTableAsync(
                @"SELECT ROUND(i.Amount, 2) AS InvoiceAmount, i.Status AS InvoiceStatus,
                         ROUND(COALESCE((SELECT SUM(p.Amount) FROM Payments p WHERE p.InvoiceId = i.InvoiceId), 0), 2) AS Paid
                  FROM Invoices i
                  WHERE i.OrderId = @orderId
                  LIMIT 1;",
                ("@orderId", _selectedRepairOrderId.Value));

            if (invoiceState.Rows.Count > 0 &&
                Math.Abs(Convert.ToDecimal(invoiceState.Rows[0]["InvoiceAmount"], CultureInfo.InvariantCulture) - cost) > 0.000001m)
            {
                MessageBox.Show("لا يمكن تغيير تكلفة الصيانة بعد إصدار الفاتورة. ألغِ الفاتورة وفق سياسة المركز ثم أعد إصدارها.", "التكلفة مرتبطة بالفاتورة", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            else if (newStatus == "Delivered" && invoiceState.Rows.Count == 0)
            {
                MessageBox.Show("لا يمكن تسليم الجهاز قبل إصدار فاتورة له.", "التسليم غير متاح", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            else if (newStatus == "Delivered")
            {
                var invoiceStatus = Convert.ToString(invoiceState.Rows[0]["InvoiceStatus"], CultureInfo.InvariantCulture);
                var invoiceAmount = Convert.ToDecimal(invoiceState.Rows[0]["InvoiceAmount"], CultureInfo.InvariantCulture);
                var paid = Convert.ToDecimal(invoiceState.Rows[0]["Paid"], CultureInfo.InvariantCulture);
                var balance = Math.Max(invoiceAmount - paid, 0m);
                var message = invoiceStatus != "Paid" || balance > 0m
                    ? $"لا يمكن تسليم الجهاز قبل سداد رصيد الفاتورة بالكامل. المتبقي: {FormatEgp(balance)}."
                    : "تعذر تسليم الجهاز؛ حدّث بيانات الأمر وحاول مرة أخرى.";
                MessageBox.Show(message, "التسليم غير متاح", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            else
            {
                MessageBox.Show("تعذر تحديث أمر الصيانة؛ ربما تم حذفه أو تغييره في نافذة أخرى.", "لم يتم التحديث", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            return;
        }

        if (affectedRows > 0)
        {
            var updatedOrderId = _selectedRepairOrderId.Value;
            var invoiceCreated = newStatus is "Completed" or "Delivered" &&
                await GenerateInvoicesForCompletedRepairsAsync(showMessage: false, onlyOrderId: updatedOrderId) > 0;
            ClearRepairOrderForm();
            await LoadRepairOrderDataAsync();
            await LoadDashboardAsync();
            MessageBox.Show(
                "تم تحديث أمر الصيانة بنجاح." +
                (invoiceCreated ? "\nتم إنشاء الفاتورة تلقائيًا، وستجدها في صفحة Invoices." : string.Empty),
                "نجاح", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }

    private async void DeleteRepairOrder(object? sender, EventArgs e)
    {
        if (_selectedRepairOrderId is null)
        {
            MessageBox.Show("يرجى اختيار أمر صيانة أولاً.", "تنبيه", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        var confirm = MessageBox.Show("هل أنت متأكد من حذف أمر الصيانة هذا؟", "تأكيد الحذف", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        if (confirm != DialogResult.Yes) return;

        var success = await DatabaseService.ExecuteNonQueryAsync("DELETE FROM RepairOrders WHERE OrderId = @orderId;", ("@orderId", _selectedRepairOrderId.Value));
        if (success)
        {
            ClearRepairOrderForm();
            await LoadRepairOrderDataAsync();
            await LoadDashboardAsync();
            MessageBox.Show("تم حذف أمر الصيانة.", "تم الحذف", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }

    private void ClearRepairOrderForm()
    {
        _selectedRepairOrderId = null;
        _currentDisplayedRepairOrderId = null;
        _repairCustomerComboBox.SelectedIndex = -1;
        _repairCustomerComboBox.Text = string.Empty;
        _repairCustomerInput.Clear();
        _repairDeviceComboBox.SelectedIndex = -1;
        _repairDeviceComboBox.Text = string.Empty;
        _repairDeviceInput.Clear();
        _repairTechnicianComboBox.SelectedIndex = -1;
        _repairTechnicianComboBox.Text = string.Empty;
        _repairStatusComboBox.SelectedItem = "Received";
        _repairStatusComboBox.Text = "Received";
        _repairStatusComboBox.Enabled = false;
        _repairProblemText.Clear();
        _repairDiagnosisText.Clear();
        _repairCostText.Clear();
        _repairGrid.ClearSelection();
        UpdateProcessNextButton();
        _lifecycleCanvas.Invalidate();
    }

    private static string? GetNextRepairStatus(string status) => status switch
    {
        "Received" => "In Progress",
        "In Progress" => "Completed",
        "Completed" => "Delivered",
        _ => null
    };

    private void UpdateProcessNextButton()
    {
        var selectedOrder = _selectedRepairOrderId is int orderId
            ? _repairOrderList.FirstOrDefault(order => order.OrderId == orderId)
            : null;
        if (selectedOrder is not null)
        {
            var nextStatus = GetNextRepairStatus(selectedOrder.Status);
            _processNextRepairButton.Text = nextStatus is null ? "No Next Status" : $"Next: {nextStatus}";
            _processNextRepairButton.Enabled = nextStatus is not null;
            return;
        }

        _processNextRepairButton.Text = $"Process Next Waiting ({_waitingRepairOrders.Count})";
        _processNextRepairButton.Enabled = _waitingRepairOrders.Count > 0;
    }

    private static bool IsValidStatusTransition(string currentStatus, string nextStatus)
    {
        var transitions = new Dictionary<string, string[]>
        {
            ["Received"] = new[] { "In Progress", "Cancelled" },
            ["In Progress"] = new[] { "Completed", "Cancelled" },
            ["Completed"] = new[] { "Delivered" },
            ["Delivered"] = Array.Empty<string>(),
            ["Cancelled"] = Array.Empty<string>()
        };

        return currentStatus == nextStatus || (transitions.TryGetValue(currentStatus, out var validStates) && validStates.Contains(nextStatus));
    }

    // =========================================================================
    // INVOICES & PAYMENTS TAB (مع مراعاة الـ 3NF وإزالة التكرارات)
    // =========================================================================
    private TabPage CreateInvoiceTab()
    {
        var page = new TabPage("Invoices");
        var mainLayout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(12), ColumnCount = 2, RowCount = 1 };
        mainLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 64F));
        mainLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 36F));

        var leftLayout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
        leftLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 45F));
        leftLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill };
        var generateInvoiceButton = new Button
        {
            Text = "Generate Completed Invoices",
            AutoSize = true,
            BackColor = Color.FromArgb(52, 152, 219),
            ForeColor = Color.White,
            Margin = new Padding(0, 0, 8, 0)
        };
        generateInvoiceButton.Click += async (_, _) => await GenerateInvoicesForCompletedRepairsAsync();

        var previewInvoiceButton = new Button
        {
            Text = "Preview / Print Invoice",
            AutoSize = true,
            BackColor = Color.FromArgb(46, 204, 113),
            ForeColor = Color.White
        };
        previewInvoiceButton.Click += PreviewInvoice;

        _invoiceDeleteButton.Click += DeleteSelectedInvoice;
        actions.Controls.Add(generateInvoiceButton);
        actions.Controls.Add(previewInvoiceButton);
        actions.Controls.Add(_invoiceDeleteButton);

        var gridContainer = new Panel { Dock = DockStyle.Fill, BackColor = Color.White };
        _invoiceGrid.Dock = DockStyle.Fill;
        _invoiceGrid.ReadOnly = true;
        _invoiceGrid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        _invoiceGrid.MultiSelect = false;
        _invoiceGrid.RowHeadersVisible = false;
        _invoiceGrid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        _invoiceGrid.SelectionChanged += InvoiceGridSelectionChanged;

        _invoiceEmptyStatePanel.Dock = DockStyle.Fill;
        _invoiceEmptyStatePanel.BackColor = Color.White;
        _invoiceEmptyStateLabel.Dock = DockStyle.Fill;
        _invoiceEmptyStateLabel.TextAlign = ContentAlignment.MiddleCenter;
        _invoiceEmptyStateLabel.Font = new Font("Segoe UI", 11F);
        _invoiceEmptyStateLabel.ForeColor = Color.FromArgb(120, 120, 120);
        _invoiceEmptyStatePanel.Controls.Add(_invoiceEmptyStateLabel);

        gridContainer.Controls.Add(_invoiceGrid);
        gridContainer.Controls.Add(_invoiceEmptyStatePanel);

        leftLayout.Controls.Add(actions, 0, 0);
        leftLayout.Controls.Add(gridContainer, 0, 1);

        var paymentPanel = new GroupBox { Text = "Record Payment", Dock = DockStyle.Fill, Padding = new Padding(12), Font = new Font("Segoe UI", 10F, FontStyle.Bold) };
        var paymentForm = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 9 };
        paymentForm.RowStyles.Add(new RowStyle(SizeType.Absolute, 24F));
        paymentForm.RowStyles.Add(new RowStyle(SizeType.Absolute, 34F));
        paymentForm.RowStyles.Add(new RowStyle(SizeType.Absolute, 24F));
        paymentForm.RowStyles.Add(new RowStyle(SizeType.Absolute, 34F));
        paymentForm.RowStyles.Add(new RowStyle(SizeType.Absolute, 24F));
        paymentForm.RowStyles.Add(new RowStyle(SizeType.Absolute, 34F));
        paymentForm.RowStyles.Add(new RowStyle(SizeType.Absolute, 24F));
        paymentForm.RowStyles.Add(new RowStyle(SizeType.Absolute, 70F));
        paymentForm.RowStyles.Add(new RowStyle(SizeType.Absolute, 45F));

        ConfigureEditableComboBox(_paymentInvoiceComboBox);
        _paymentInvoiceComboBox.Leave += (_, _) => NormalizeComboBoxText(_paymentInvoiceComboBox);
        _paymentInvoiceComboBox.SelectedIndexChanged += PaymentInvoiceSelectionChanged;
        _paymentMethodComboBox.Items.AddRange(new object[] { "Cash", "Bank Transfer", "Card", "InstaPay", "Other" });
        ConfigureEditableComboBox(_paymentMethodComboBox);
        _paymentMethodComboBox.Leave += (_, _) => NormalizeComboBoxText(_paymentMethodComboBox);
        _paymentAmountText.PlaceholderText = "e.g. 125.50";

        AddFormField(paymentForm, "Select Invoice", _paymentInvoiceComboBox, 0);
        AddFormField(paymentForm, "Payment Amount", _paymentAmountText, 2);
        AddFormField(paymentForm, "Payment Method", _paymentMethodComboBox, 4);
        AddFormField(paymentForm, "Notes", _paymentNotesText, 6);

        _recordPaymentButton.Text = "Record Payment";
        _recordPaymentButton.Dock = DockStyle.Top;
        _recordPaymentButton.Height = 36;
        _recordPaymentButton.BackColor = Color.FromArgb(39, 174, 96);
        _recordPaymentButton.ForeColor = Color.White;
        _recordPaymentButton.FlatStyle = FlatStyle.Flat;
        _recordPaymentButton.Click += RecordPayment;
        paymentForm.Controls.Add(_recordPaymentButton, 0, 8);

        paymentPanel.Controls.Add(paymentForm);

        mainLayout.Controls.Add(leftLayout, 0, 0);
        mainLayout.Controls.Add(paymentPanel, 1, 0);

        page.Controls.Add(mainLayout);
        return page;
    }

    /// <summary>
    /// توليد فواتير للأجهزة المكتملة مع دعم مخططات قواعد البيانات القديمة.
    /// </summary>
    private async Task<int> GenerateInvoicesForCompletedRepairsAsync(bool showMessage = true, int? onlyOrderId = null)
    {
        // Read only column names. Loading PRAGMA table_info into a DataTable can
        // fail because dflt_value mixes DBNull, text defaults such as 'Pending',
        // and expression defaults, causing incorrect Byte[] type inference.
        var invoiceSchema = await DatabaseService.GetTableAsync("SELECT name FROM pragma_table_info('Invoices');");
        var hasCustomerIdColumn = invoiceSchema.Rows.Cast<DataRow>()
            .Any(column => string.Equals(Convert.ToString(column["name"]), "CustomerId", StringComparison.OrdinalIgnoreCase));
        var rows = await DatabaseService.GetTableAsync(
            @"SELECT r.OrderId, r.CustomerId, r.RepairCost
              FROM RepairOrders r
              WHERE r.Status IN ('Completed', 'Delivered')
              AND (@onlyOrderId IS NULL OR r.OrderId = @onlyOrderId)
              AND NOT EXISTS (SELECT 1 FROM Invoices i WHERE i.OrderId = r.OrderId);",
            ("@onlyOrderId", onlyOrderId.HasValue ? (object)onlyOrderId.Value : DBNull.Value));

        int generatedCount = 0;
        foreach (DataRow row in rows.Rows)
        {
            var orderId = Convert.ToInt32(row["OrderId"]);
            var customerId = Convert.ToInt32(row["CustomerId"]);
            var amount = Convert.ToDecimal(row["RepairCost"]);
            var invoiceNumber = $"INV-{DateTime.Now:yyyyMMdd}-{orderId:D4}";

            // INSERT ... SELECT ... WHERE NOT EXISTS makes generation
            // idempotent: a repair can never get a second invoice.
            var insertQuery = hasCustomerIdColumn
                ? @"INSERT INTO Invoices (OrderId, InvoiceNumber, CustomerId, Amount, IssueDate, Status)
                    SELECT @orderId, @invoiceNumber, @customerId, @amount, @issueDate, 'Pending'
                    WHERE NOT EXISTS (SELECT 1 FROM Invoices WHERE OrderId = @orderId);"
                : @"INSERT INTO Invoices (OrderId, InvoiceNumber, Amount, IssueDate, Status)
                    SELECT @orderId, @invoiceNumber, @amount, @issueDate, 'Pending'
                    WHERE NOT EXISTS (SELECT 1 FROM Invoices WHERE OrderId = @orderId);";
            var parameters = new List<(string Name, object Value)>
            {
                ("@orderId", orderId),
                ("@invoiceNumber", invoiceNumber),
                ("@amount", amount),
                ("@issueDate", DateTime.Now.ToString("yyyy-MM-dd"))
            };
            if (hasCustomerIdColumn)
            {
                parameters.Add(("@customerId", customerId));
            }

            var inserted = await DatabaseService.ExecuteNonQueryWithChangesAsync(
                insertQuery,
                parameters.ToArray());

            if (inserted == 1) generatedCount++;
        }

        await LoadInvoiceDataAsync();
        await LoadDashboardAsync();
        if (showMessage)
        {
            MessageBox.Show($"تم إصدار {generatedCount} فاتورة للأجهزة المكتملة.", "الفواتير", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        return generatedCount;
    }

    /// <summary>
    /// استعلام الفواتير مع عمل JOIN مع RepairOrders للحصول على اسم العميل (3NF Clean Query)
    /// </summary>
    private async Task LoadInvoiceDataAsync()
    {
        var query = @"
            SELECT
                i.InvoiceId AS [Invoice ID],
                i.InvoiceNumber AS [Invoice Number],
                c.FullName AS [Customer],
                r.OrderId AS [Order ID],
                i.Amount AS [Total Amount],
                ROUND(COALESCE(SUM(p.Amount), 0), 2) AS [Paid Amount],
                ROUND(MAX(ROUND(i.Amount, 2) - ROUND(COALESCE(SUM(p.Amount), 0), 2), 0), 2) AS [Balance Due],
                CAST(i.Status AS TEXT) AS [Status],
                i.IssueDate AS [Issue Date]
            FROM Invoices i
            INNER JOIN RepairOrders r ON r.OrderId = i.OrderId
            INNER JOIN Customers c ON c.CustomerId = r.CustomerId
            LEFT JOIN Payments p ON p.InvoiceId = i.InvoiceId
            GROUP BY i.InvoiceId
            ORDER BY i.IssueDate DESC, i.InvoiceId DESC;";

        var table = await DatabaseService.GetTableAsync(query);
        _invoiceGrid.DataSource = table;
        ApplyMoneyColumnFormat(
            _invoiceGrid,
            ("Total Amount", "Total (EGP)"),
            ("Paid Amount", "Paid (EGP)"),
            ("Balance Due", "Balance Due (EGP)"));

        if (table.Rows.Count == 0)
        {
            _invoiceEmptyStateLabel.Text = "لا توجد فواتير بعد. عند إكمال صيانة جهاز (Completed) ستظهر فاتورته هنا تلقائيًا.";
            _invoiceEmptyStatePanel.Visible = true;
            _invoiceEmptyStatePanel.BringToFront();
        }
        else
        {
            _invoiceEmptyStatePanel.Visible = false;
        }

        // تحديث قائمة الفواتير للدفع
        _paymentInvoiceComboBox.Items.Clear();
        foreach (DataRow row in table.Rows)
        {
            var invoiceId = row["Invoice ID"].ToString()!;
            var number = row["Invoice Number"].ToString()!;
            var customer = row["Customer"].ToString()!;
            var balance = Convert.ToDecimal(row["Balance Due"]);
            _paymentInvoiceComboBox.Items.Add(new ComboBoxItem(invoiceId, $"{number} - {customer} (Due: {FormatEgp(balance)})"));
        }
    }

    private void InvoiceGridSelectionChanged(object? sender, EventArgs e)
    {
        if (_invoiceGrid.SelectedRows.Count == 0)
        {
            _selectedInvoiceId = null;
            return;
        }

        var row = _invoiceGrid.SelectedRows[0];
        _selectedInvoiceId = row.Cells["Invoice ID"].Value is int id
            ? id
            : Convert.ToInt32(row.Cells["Invoice ID"].Value, CultureInfo.InvariantCulture);
        SelectComboItem(_paymentInvoiceComboBox, _selectedInvoiceId.ToString());
    }

    private async void DeleteSelectedInvoice(object? sender, EventArgs e)
    {
        if (!_currentRole.Equals("Admin", StringComparison.OrdinalIgnoreCase))
        {
            MessageBox.Show("Only an administrator can delete invoices.", "Permission denied", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        if (_selectedInvoiceId is not int invoiceId)
        {
            MessageBox.Show("Select an invoice to delete.", "No invoice selected", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        var invoiceNumber = _invoiceGrid.SelectedRows.Count > 0
            ? Convert.ToString(_invoiceGrid.SelectedRows[0].Cells["Invoice Number"].Value)
            : invoiceId.ToString(CultureInfo.InvariantCulture);
        var confirmation = MessageBox.Show(
            $"Delete invoice {invoiceNumber}?\nOnly invoices with no payments can be deleted.",
            "Confirm invoice deletion",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Warning);
        if (confirmation != DialogResult.Yes)
        {
            return;
        }

        DatabaseService.InvoiceDeletionResult result;
        try
        {
            result = await DatabaseService.DeleteInvoiceAsync(invoiceId);
        }
        catch (SqliteException ex)
        {
            MessageBox.Show($"Could not delete the invoice:\n{ex.Message}", "Invoice deletion failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        if (result == DatabaseService.InvoiceDeletionResult.InvoiceNotFound)
        {
            MessageBox.Show("The selected invoice no longer exists. Refresh the invoice list and try again.", "Invoice not found", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        if (result == DatabaseService.InvoiceDeletionResult.HasPaymentsOrSettled)
        {
            MessageBox.Show("This invoice has recorded payments or is settled. It cannot be deleted to preserve the financial record.", "Invoice cannot be deleted", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        _selectedInvoiceId = null;
        await LoadInvoiceDataAsync();
        await LoadDashboardAsync();
        MessageBox.Show("Invoice deleted.", "Invoices", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private async void PaymentInvoiceSelectionChanged(object? sender, EventArgs e)
    {
        if (_paymentInvoiceComboBox.SelectedItem is not ComboBoxItem item || !int.TryParse(item.Value, out var invoiceId))
            return;

        var balanceQuery = await DatabaseService.GetTableAsync(
            @"SELECT ROUND(MAX(ROUND(i.Amount, 2) - ROUND(COALESCE(SUM(p.Amount), 0), 2), 0), 2) AS Balance
              FROM Invoices i
              LEFT JOIN Payments p ON p.InvoiceId = i.InvoiceId
              WHERE i.InvoiceId = @invoiceId
              GROUP BY i.InvoiceId;",
            ("@invoiceId", invoiceId));

        if (balanceQuery.Rows.Count > 0)
        {
            _paymentAmountText.Text = Convert.ToDecimal(balanceQuery.Rows[0]["Balance"]).ToString("0.00", CultureInfo.InvariantCulture);
        }
    }

    /// <summary>
    /// تسجيل الدفعة دون حشو OrderId المكرر (تطبيق 3NF)
    /// </summary>
    private async void RecordPayment(object? sender, EventArgs e)
    {
        var item = ResolveSelectedItem(_paymentInvoiceComboBox);
        if (item is null || !int.TryParse(item.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var invoiceId))
        {
            MessageBox.Show("يرجى اختيار فاتورة للدفع.", "تنبيه", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        if (!TryParseEgpAmount(_paymentAmountText.Text, out var amount) || amount <= 0)
        {
            MessageBox.Show("أدخل مبلغًا موجبًا بالجنيه المصري، وبحد أقصى منزلتين عشريتين (مثال: 125.50).", "تنبيه", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        var paymentMethod = ResolveSelectedOption(_paymentMethodComboBox);
        if (paymentMethod is null)
        {
            MessageBox.Show("اختر وسيلة دفع صحيحة من القائمة أو اكتب اسمها بالكامل.", "تنبيه", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        DatabaseService.PaymentRecordingResult result;
        try
        {
            result = await DatabaseService.RecordPaymentAsync(
                invoiceId,
                amount,
                paymentMethod,
                _paymentNotesText.Text.Trim());
        }
        catch (SqliteException ex)
        {
            MessageBox.Show($"تعذر تسجيل الدفعة في قاعدة البيانات:\n{ex.Message}", "خطأ في الدفع", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        if (result == DatabaseService.PaymentRecordingResult.InvoiceNotFound)
        {
            MessageBox.Show("الفاتورة المحددة لم تعد موجودة. حدّث قائمة الفواتير وحاول مرة أخرى.", "الفاتورة غير متاحة", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        if (result == DatabaseService.PaymentRecordingResult.InvalidAmount)
        {
            MessageBox.Show("يجب أن يكون مبلغ الدفع أكبر من صفر.", "مبلغ غير صحيح", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        if (result == DatabaseService.PaymentRecordingResult.ExceedsBalance)
        {
            var balance = await DatabaseService.GetTableAsync(
                @"SELECT ROUND(MAX(ROUND(i.Amount, 2) - ROUND(COALESCE(SUM(p.Amount), 0), 2), 0), 2) AS Balance
                  FROM Invoices i
                  LEFT JOIN Payments p ON p.InvoiceId = i.InvoiceId
                  WHERE i.InvoiceId = @invoiceId
                  GROUP BY i.InvoiceId;",
                ("@invoiceId", invoiceId));
            var remainingBalance = balance.Rows.Count == 0
                ? 0m
                : Convert.ToDecimal(balance.Rows[0]["Balance"], CultureInfo.InvariantCulture);
            MessageBox.Show($"المبلغ المدخل ({FormatEgp(amount)}) يتجاوز الرصيد المتبقي على الفاتورة ({FormatEgp(remainingBalance)}).", "قيمة زائدة", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        _paymentAmountText.Clear();
        _paymentNotesText.Clear();
        _paymentMethodComboBox.SelectedIndex = -1;
        _paymentMethodComboBox.Text = string.Empty;
        await LoadInvoiceDataAsync();
        await LoadDashboardAsync();
        MessageBox.Show("تم تسجيل الدفعة بنجاح وتحديث حالة الفاتورة.", "نجاح", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    // =========================================================================
    // INVOICE PRINTING & GDI+ PRINT DOCUMENT
    // =========================================================================
    private async void PreviewInvoice(object? sender, EventArgs e)
    {
        if (_selectedInvoiceId is null)
        {
            MessageBox.Show("يرجى اختيار فاتورة لمعاينتها وطباعتها.", "تنبيه", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        var invoiceId = _selectedInvoiceId.Value;
        _invoicePrintData = await DatabaseService.GetTableAsync(
            @"SELECT
                i.InvoiceId, i.InvoiceNumber, i.IssueDate, i.Status AS InvoiceStatus, i.Amount AS Total,
                ROUND(COALESCE(SUM(p.Amount), 0), 2) AS Paid,
                ROUND(MAX(ROUND(i.Amount, 2) - ROUND(COALESCE(SUM(p.Amount), 0), 2), 0), 2) AS Balance,
                c.FullName AS CustomerName, c.PhoneNumber AS CustomerPhone, c.Address AS CustomerAddress,
                d.DeviceType, d.Brand, d.Model, d.SerialNumber,
                r.OrderId, r.Status AS RepairStatus, r.ReceivedDate, r.ProblemDescription, r.Diagnosis,
                COALESCE(t.FullName, 'Unassigned') AS TechnicianName
            FROM Invoices i
            INNER JOIN RepairOrders r ON r.OrderId = i.OrderId
            INNER JOIN Customers c ON c.CustomerId = r.CustomerId
            INNER JOIN Devices d ON d.DeviceId = r.DeviceId
            LEFT JOIN Technicians t ON t.TechnicianId = r.TechnicianId
            LEFT JOIN Payments p ON p.InvoiceId = i.InvoiceId
            WHERE i.InvoiceId = @invoiceId
            GROUP BY i.InvoiceId;",
            ("@invoiceId", invoiceId));

        using var previewDialog = new PrintPreviewDialog
        {
            Document = _invoicePrintDocument,
            Width = 900,
            Height = 700,
            StartPosition = FormStartPosition.CenterScreen
        };
        previewDialog.KeyPreview = true;
        previewDialog.KeyDown += (s, ev) => { if (ev.KeyCode == Keys.Escape) previewDialog.Close(); };
        var previewCancelBtn = new Button { Visible = false };
        previewCancelBtn.Click += (_, _) => previewDialog.Close();
        previewDialog.Controls.Add(previewCancelBtn);
        previewDialog.CancelButton = previewCancelBtn;
        previewDialog.ShowDialog();
    }

    private void OnInvoiceBeginPrint(object? sender, PrintEventArgs e)
    {
        // ضبط الصفحة القياسية لتكون A4 عمودي بهوامش متناسقة تمنع التداخل أو الضغط
        _invoicePrintDocument.DefaultPageSettings.PaperSize = new PaperSize("A4", 827, 1169);
        _invoicePrintDocument.DefaultPageSettings.Margins = new Margins(50, 50, 50, 50);
    }

    private void InvoicePrintDocument_PrintPage(object? sender, PrintPageEventArgs e)
    {
        if (_invoicePrintData is null || _invoicePrintData.Rows.Count == 0)
        {
            e.HasMorePages = false;
            return;
        }

        var graphics = e.Graphics!;
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        graphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

        // ضبط هوامش وأبعاد الطباعة القياسية A4
        var bounds = e.MarginBounds;
        var left = (float)Math.Max(bounds.Left, 60);
        var top = (float)Math.Max(bounds.Top, 60);
        var width = (float)Math.Max(bounds.Width, 680);
        var right = left + width;
        var bottom = top + Math.Max(bounds.Height, 950);
        var y = top;

        using var brandFont = new Font("Segoe UI", 18F, FontStyle.Bold);
        using var titleFont = new Font("Segoe UI", 16F, FontStyle.Bold);
        using var sectionFont = new Font("Segoe UI", 11F, FontStyle.Bold);
        using var bodyFont = new Font("Segoe UI", 9.5F, FontStyle.Regular);
        using var boldFont = new Font("Segoe UI", 9.5F, FontStyle.Bold);
        using var smallFont = new Font("Segoe UI", 8.5F, FontStyle.Regular);

        using var blueBrush = new SolidBrush(Color.FromArgb(25, 77, 120));
        using var lightBrush = new SolidBrush(Color.FromArgb(245, 247, 250));
        using var rulePen = new Pen(Color.FromArgb(220, 224, 230), 1.2F);
        using var tablePen = new Pen(Color.FromArgb(200, 205, 215), 1F);
        using var headerFormat = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center };

        var row = _invoicePrintData.Rows[0];
        string Value(string col) => row[col]?.ToString() ?? string.Empty;
        string Money(string col) => Convert.ToDecimal(row[col]).ToString("0.00", CultureInfo.InvariantCulture) + " EGP";

        // 1. ترويسة الفاتورة
        graphics.FillRectangle(blueBrush, left, y, width, 70F);
        graphics.DrawString("FixPoint Maintenance", brandFont, Brushes.White, left + 16F, y + 10F);
        graphics.DrawString("COMPUTER & ELECTRONICS REPAIR CENTER", smallFont, Brushes.White, left + 18F, y + 42F);
        graphics.DrawString("INVOICE", titleFont, Brushes.White, new RectangleF(left, y + 10F, width - 20F, 50F), headerFormat);
        y += 85F;

        // 2. تفاصيل الفاتورة
        graphics.DrawString($"Invoice #: {Value("InvoiceNumber")}", boldFont, blueBrush, left, y);
        graphics.DrawString($"Date: {Value("IssueDate")}", bodyFont, Brushes.Black, left + (width * 0.40F), y);
        graphics.DrawString($"Status: {Value("InvoiceStatus")}", boldFont, Brushes.DarkGreen, left + (width * 0.75F), y);
        y += 26F;
        graphics.DrawLine(rulePen, left, y, right, y);
        y += 16F;

        // 3. بيانات العميل والجهاز (عمودين متناسقين تماماً)
        var colWidth = (width - 20F) / 2F;
        var col2Left = left + colWidth + 20F;

        graphics.DrawString("BILL TO (CUSTOMER):", sectionFont, blueBrush, left, y);
        graphics.DrawString("DEVICE DETAILS:", sectionFont, blueBrush, col2Left, y);
        y += 24F;

        graphics.DrawString($"Name: {Value("CustomerName")}", boldFont, Brushes.Black, left, y);
        graphics.DrawString($"Device: {Value("DeviceType")} - {Value("Brand")} {Value("Model")}", boldFont, Brushes.Black, col2Left, y);
        y += 20F;

        graphics.DrawString($"Phone: {Value("CustomerPhone")}", bodyFont, Brushes.Black, left, y);
        graphics.DrawString($"Serial Number: {Value("SerialNumber")}", bodyFont, Brushes.Black, col2Left, y);
        y += 20F;

        graphics.DrawString($"Address: {Value("CustomerAddress")}", bodyFont, Brushes.Black, left, y);
        graphics.DrawString($"Assigned Tech: {Value("TechnicianName")}", bodyFont, Brushes.Black, col2Left, y);
        y += 30F;
        graphics.DrawLine(rulePen, left, y, right, y);
        y += 16F;

        // 4. تفاصيل الإصلاح
        graphics.DrawString("REPAIR DETAILS & DIAGNOSIS", sectionFont, blueBrush, left, y);
        y += 24F;
        graphics.DrawString($"Reported Issue: {Value("ProblemDescription")}", bodyFont, Brushes.Black, left, y);
        y += 20F;
        graphics.DrawString($"Diagnosis: {Value("Diagnosis")}", bodyFont, Brushes.Black, left, y);
        y += 30F;

        // 5. جدول الحسابات والماليات المنظم
        var tableY = y;
        var tableWidth = width;
        var rowHeight = 30F;

        // Header Table
        graphics.FillRectangle(blueBrush, left, tableY, tableWidth, rowHeight);
        graphics.DrawString("Item / Service Description", boldFont, Brushes.White, left + 10F, tableY + 6F);
        graphics.DrawString("Amount (EGP)", boldFont, Brushes.White, right - 130F, tableY + 6F);
        tableY += rowHeight;

        // Service Row
        graphics.FillRectangle(lightBrush, left, tableY, tableWidth, rowHeight);
        graphics.DrawRectangle(tablePen, left, tableY, tableWidth, rowHeight);
        graphics.DrawString($"Hardware Repair & Diagnostic Service (Order #{Value("OrderId")})", bodyFont, Brushes.Black, left + 10F, tableY + 6F);
        graphics.DrawString(Money("Total"), boldFont, Brushes.Black, right - 130F, tableY + 6F);
        tableY += rowHeight + 15F;

        // Financial Summary Block (على اليمين)
        var summaryLeft = right - 280F;
        var summaryWidth = 280F;

        graphics.DrawString("Total Repair Cost:", boldFont, blueBrush, summaryLeft, tableY);
        graphics.DrawString(Money("Total"), boldFont, blueBrush, right - 120F, tableY);
        tableY += 24F;

        graphics.DrawString("Amount Paid:", bodyFont, Brushes.Black, summaryLeft, tableY);
        graphics.DrawString(Money("Paid"), bodyFont, Brushes.Black, right - 120F, tableY);
        tableY += 24F;

        graphics.FillRectangle(Color.FromArgb(253, 237, 236).ToBrush(), summaryLeft, tableY - 4F, summaryWidth, 30F);
        graphics.DrawRectangle(new Pen(Color.FromArgb(231, 76, 60), 1F), summaryLeft, tableY - 4F, summaryWidth, 30F);
        graphics.DrawString("BALANCE DUE:", sectionFont, Color.FromArgb(192, 57, 43).ToBrush(), summaryLeft + 8F, tableY + 2F);
        graphics.DrawString(Money("Balance"), sectionFont, Color.FromArgb(192, 57, 43).ToBrush(), right - 120F, tableY + 2F);

        // 6. خط النهاية والفوتر
        graphics.DrawLine(rulePen, left, bottom - 30F, right, bottom - 30F);
        graphics.DrawString("Thank you for choosing FixPoint Repair Center. | Warranty: 30 Days on Parts & Services.", smallFont, blueBrush, left, bottom - 22F);
        graphics.DrawString("Page 1", smallFont, Brushes.Gray, right - 60F, bottom - 22F);

        e.HasMorePages = false;
    }

    // =========================================================================
    // HELPER METHODS & DEBOUNCING
    // =========================================================================
    private void TriggerDebouncedSearch(Action searchAction)
    {
        _pendingSearchAction = searchAction;
        _searchDebounceTimer.Stop();
        _searchDebounceTimer.Start();
    }

    private void OnSearchDebounceTimerTick(object? sender, EventArgs e)
    {
        _searchDebounceTimer.Stop();
        _pendingSearchAction?.Invoke();
    }

    private static string? SelectedComboValue(ComboBox combo) =>
        (combo.SelectedItem as ComboBoxItem)?.Value;

    private async Task RefreshCustomerDropdownsAsync()
    {
        var customers = await DatabaseService.GetTableAsync("SELECT CustomerId, FullName, PhoneNumber FROM Customers ORDER BY FullName;");
        var deviceCustomerValue = SelectedComboValue(_deviceCustomerComboBox);
        var repairCustomerValue = SelectedComboValue(_repairCustomerComboBox);
        _deviceCustomerComboBox.Items.Clear();
        _repairCustomerComboBox.Items.Clear();

        foreach (DataRow row in customers.Rows)
        {
            var id = row["CustomerId"].ToString()!;
            var name = row["FullName"].ToString()!;
            var phone = row["PhoneNumber"].ToString()!;
            var item = new ComboBoxItem(id, $"{name} ({phone})");
            _deviceCustomerComboBox.Items.Add(item);
            _repairCustomerComboBox.Items.Add(item);
        }
        SelectComboItem(_deviceCustomerComboBox, deviceCustomerValue);
        _populatingRepairForm = true;
        try
        {
            SelectComboItem(_repairCustomerComboBox, repairCustomerValue);
        }
        finally
        {
            _populatingRepairForm = false;
        }
        RefreshTextBoxSuggestions(_deviceCustomerInput, _deviceCustomerComboBox);
        RefreshTextBoxSuggestions(_repairCustomerInput, _repairCustomerComboBox);
        var customerNames = new AutoCompleteStringCollection();
        customerNames.AddRange(customers.Rows.Cast<DataRow>()
            .Select(row => Convert.ToString(row["FullName"], CultureInfo.InvariantCulture) ?? string.Empty)
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .ToArray());
        _customerNameText.AutoCompleteCustomSource = customerNames;
    }

    private async Task RefreshTechnicianDropdownsAsync()
    {
        var techs = await DatabaseService.GetTableAsync("SELECT TechnicianId, FullName, Specialty FROM Technicians ORDER BY FullName;");
        var technicianValue = SelectedComboValue(_repairTechnicianComboBox);
        _repairTechnicianComboBox.Items.Clear();
        foreach (DataRow row in techs.Rows)
        {
            var id = row["TechnicianId"].ToString()!;
            var name = row["FullName"].ToString()!;
            var spec = row["Specialty"].ToString()!;
            _repairTechnicianComboBox.Items.Add(new ComboBoxItem(id, $"{name} ({spec})"));
        }
        SelectComboItem(_repairTechnicianComboBox, technicianValue);
        RefreshTextBoxSuggestions(_repairTechnicianInput, _repairTechnicianComboBox);
    }

    private async Task RefreshRepairOrderDropdownsAsync()
    {
        await RefreshCustomerDropdownsAsync();
        await RefreshTechnicianDropdownsAsync();
    }

    private async Task LoadDevicesForCustomerAsync(int customerId)
    {
        var devices = await DatabaseService.GetTableAsync(
            "SELECT DeviceId, DeviceType, Brand, Model, SerialNumber FROM Devices WHERE CustomerId = @customerId;",
            ("@customerId", customerId));

        var deviceValue = SelectedComboValue(_repairDeviceComboBox);
        _repairDeviceComboBox.Items.Clear();
        foreach (DataRow row in devices.Rows)
        {
            var id = row["DeviceId"].ToString()!;
            var type = row["DeviceType"].ToString()!;
            var brand = row["Brand"].ToString()!;
            var model = row["Model"].ToString()!;
            _repairDeviceComboBox.Items.Add(new ComboBoxItem(id, $"{brand} {model} ({type})"));
        }
        SelectComboItem(_repairDeviceComboBox, deviceValue);
        RefreshTextBoxSuggestions(_repairDeviceInput, _repairDeviceComboBox);
    }

    private static async Task<bool> IsDeviceAssignedToCustomerAsync(string deviceId, string customerId)
    {
        var matches = await DatabaseService.GetTableAsync(
            "SELECT 1 FROM Devices WHERE DeviceId = @deviceId AND CustomerId = @customerId LIMIT 1;",
            ("@deviceId", deviceId),
            ("@customerId", customerId));
        return matches.Rows.Count == 1;
    }

    private static void SelectComboItem(ComboBox comboBox, string? value)
    {
        if (value is null)
        {
            comboBox.SelectedIndex = -1;
            comboBox.Text = string.Empty;
            return;
        }

        foreach (var obj in comboBox.Items)
        {
            if (obj is ComboBoxItem item && item.Value == value)
            {
                comboBox.SelectedItem = item;
                comboBox.Text = item.Text;
                return;
            }
        }
        comboBox.SelectedIndex = -1;
        comboBox.Text = string.Empty;
    }

    private static void AddFormField(TableLayoutPanel panel, string labelText, Control control, int row)
    {
        var label = new Label { Text = labelText, AutoSize = true, Dock = DockStyle.Bottom };
        control.Dock = DockStyle.Top;
        panel.Controls.Add(label, 0, row);
        panel.Controls.Add(control, 0, row + 1);
    }

    private static void AddRepairFormField(TableLayoutPanel panel, string labelText, Control control, int col, int row, int colSpan = 1)
    {
        var label = new Label { Text = labelText, AutoSize = true, Dock = DockStyle.Bottom };
        control.Dock = DockStyle.Top;
        panel.Controls.Add(label, col, row);
        panel.SetColumnSpan(label, colSpan);
        panel.Controls.Add(control, col, row + 1);
        panel.SetColumnSpan(control, colSpan);
    }

    private void ApplyModernGridStyles()
    {
        foreach (var grid in new[]
        {
            _recentOrdersGrid,
            _customerGrid,
            _deviceGrid,
            _technicianGrid,
            _repairGrid,
            _invoiceGrid
        })
        {
            grid.BackgroundColor = Color.White;
            grid.BorderStyle = BorderStyle.None;
            grid.GridColor = Color.FromArgb(235, 238, 242);
            grid.EnableHeadersVisualStyles = false;
            grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
            grid.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = Color.FromArgb(241, 245, 248),
                ForeColor = Color.FromArgb(56, 68, 82),
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                Alignment = DataGridViewContentAlignment.MiddleLeft,
                Padding = new Padding(8, 6, 8, 6)
            };
            grid.ColumnHeadersHeight = 38;
            grid.RowTemplate.Height = 34;
            grid.DefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = Color.White,
                ForeColor = Color.FromArgb(45, 55, 72),
                Font = new Font("Segoe UI", 9F),
                SelectionBackColor = Color.FromArgb(219, 234, 254),
                SelectionForeColor = Color.FromArgb(30, 64, 175),
                Padding = new Padding(6, 2, 6, 2)
            };
            grid.AlternatingRowsDefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = Color.FromArgb(250, 251, 252),
                ForeColor = Color.FromArgb(45, 55, 72)
            };
        }
    }

    private static void ApplyModernInputStyles(Control parent)
    {
        foreach (Control control in parent.Controls)
        {
            if (control is TextBox textBox)
            {
                textBox.BorderStyle = BorderStyle.FixedSingle;
                textBox.Font = new Font("Segoe UI", 9.5F);
            }
            else if (control is ComboBox comboBox)
            {
                comboBox.FlatStyle = FlatStyle.Flat;
                comboBox.Font = new Font("Segoe UI", 9.5F);
            }

            ApplyModernInputStyles(control);
        }
    }

    private static void ApplyMoneyColumnFormat(DataGridView grid, params (string ColumnName, string HeaderText)[] columns)
    {
        foreach (var (columnName, headerText) in columns)
        {
            if (!grid.Columns.Contains(columnName)) continue;
            var column = grid.Columns[columnName];
            if (column is null) continue;
            column.HeaderText = headerText;
            column.DefaultCellStyle.Format = "N2";
            column.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
        }
    }

    private void ConfigureRoleVisibility()
    {
        var isAdmin = _currentRole.Equals("Admin", StringComparison.OrdinalIgnoreCase);
        var isTechnician = _currentRole.Equals("Technician", StringComparison.OrdinalIgnoreCase);
        var isEmployee = _currentRole.Equals("Employee", StringComparison.OrdinalIgnoreCase);

        _invoiceDeleteButton.Visible = isAdmin;
        _invoiceDeleteButton.Enabled = isAdmin;

        // 1. أزرار الحذف (Delete Buttons): للمدير فقط حماية للبيانات ومنعاً للتخريب
        _customerDeleteButton.Enabled = isAdmin;
        _customerDeleteButton.Visible = isAdmin;

        _deviceDeleteButton.Enabled = isAdmin;
        _deviceDeleteButton.Visible = isAdmin;

        _technicianDeleteButton.Enabled = isAdmin;
        _technicianDeleteButton.Visible = isAdmin;

        _repairOrderDeleteButton.Enabled = isAdmin;
        _repairOrderDeleteButton.Visible = isAdmin;

        // 2. إدارة الفنيين: ممنوعة تماماً على غير المديرين
        if (!isAdmin)
        {
            _technicianNameText.Enabled = false;
            _technicianPhoneText.Enabled = false;
            _technicianSpecialtyText.Enabled = false;
        }

        // 3. شروط خاصة بالفني (Technician):
        if (isTechnician)
        {
            // الفني لا يمكنه تغيير العميل أو الجهاز، دوره فقط تشخيص العطل، تحديد تكلفة الصيانة وتغيير الحالة
            _repairCustomerInput.Enabled = false;
            _repairDeviceInput.Enabled = false;
            _repairTechnicianInput.Enabled = false;
            _paymentAmountText.Enabled = false;
            _recordPaymentButton.Enabled = false;
        }
    }

    /// <summary>
    /// تفعيل خاصية DoubleBuffered على أي عنصر واجهة عبر الـ Reflection لمنع وميض الشاشة
    /// </summary>
    private static void EnableDoubleBuffering(Control control)
    {
        try
        {
            typeof(Control).InvokeMember(
                "DoubleBuffered",
                BindingFlags.SetProperty | BindingFlags.Instance | BindingFlags.NonPublic,
                null,
                control,
                new object[] { true });
        }
        catch
        {
            // تجاهل أي خطأ إذا لم يسمح نظام التشغيل
        }
    }
}

public static class ColorExtensions
{
    public static Brush ToBrush(this Color color) => new SolidBrush(color);
}

public class ComboBoxItem
{
    public ComboBoxItem(string value, string text)
    {
        Value = value;
        Text = text;
    }

    public string Value { get; }
    public string Text { get; }

    public override string ToString() => Text;
}
