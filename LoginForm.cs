using System.Drawing;
using System.Windows.Forms;

namespace FixPoint;

public class LoginForm : Form
{
    private readonly TextBox _txtUsername = new();
    private readonly TextBox _txtPassword = new();
    private readonly CheckBox _chkShowPassword = new();
    private readonly Button _btnLogin = new();
    private readonly Label _lblStatus = new();

    public LoginForm()
    {
        InitializeComponent();
        DatabaseService.Initialize();
    }

    private void InitializeComponent()
    {
        Text = "FixPoint - Login";
        StartPosition = FormStartPosition.CenterScreen;
        Size = new Size(860, 520);
        MinimumSize = new Size(760, 520);
        BackColor = Color.White;
        FormBorderStyle = FormBorderStyle.FixedDialog;

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 46F));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 54F));

        var brandPanel = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.FromArgb(20, 33, 48),
            Padding = new Padding(42)
        };

        var brandLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3
        };
        brandLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 90F));
        brandLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        brandLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 50F));

        var logo = new Label
        {
            Text = "FP",
            Font = new Font("Segoe UI", 24F, FontStyle.Bold),
            ForeColor = Color.White,
            BackColor = Color.FromArgb(41, 128, 185),
            TextAlign = ContentAlignment.MiddleCenter,
            Size = new Size(82, 82)
        };
        var brandCopy = new Panel { Dock = DockStyle.Fill };
        var brandTitle = new Label
        {
            Text = "FIXPOINT",
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 28F, FontStyle.Bold),
            Dock = DockStyle.Top,
            Height = 48
        };
        var brandText = new Label
        {
            Text = "Computer Maintenance\nManagement System",
            ForeColor = Color.FromArgb(166, 183, 199),
            Font = new Font("Segoe UI", 12F),
            Dock = DockStyle.Fill
        };
        brandCopy.Controls.Add(brandText);
        brandCopy.Controls.Add(brandTitle);

        var brandFooter = new Label
        {
            Text = "Secure repair operations",
            ForeColor = Color.FromArgb(166, 183, 199),
            Font = new Font("Segoe UI", 9F),
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.BottomLeft
        };
        brandLayout.Controls.Add(logo, 0, 0);
        brandLayout.Controls.Add(brandCopy, 0, 1);
        brandLayout.Controls.Add(brandFooter, 0, 2);
        brandPanel.Controls.Add(brandLayout);

        var formPanel = new Panel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(46, 38, 46, 24),
            BackColor = Color.White
        };

        var formTitle = new Label
        {
            Text = "Welcome back",
            ForeColor = Color.FromArgb(33, 43, 54),
            Font = new Font("Segoe UI", 20F, FontStyle.Bold),
            Dock = DockStyle.Top,
            Height = 42
        };
        var formSubtitle = new Label
        {
            Text = "Sign in to continue to FixPoint",
            ForeColor = Color.FromArgb(108, 117, 125),
            Font = new Font("Segoe UI", 10F),
            Dock = DockStyle.Top,
            Height = 34
        };

        var fields = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 7,
            Padding = new Padding(0, 12, 0, 0)
        };
        var fieldHeights = new[] { 24F, 42F, 24F, 42F, 32F, 48F, 50F };
        foreach (var height in fieldHeights)
        {
            fields.RowStyles.Add(new RowStyle(SizeType.Absolute, height));
        }

        var usernameLabel = new Label
        {
            Text = "Username",
            Dock = DockStyle.Fill,
            ForeColor = Color.FromArgb(73, 80, 87),
            Font = new Font("Segoe UI", 9F, FontStyle.Bold)
        };

        var passwordLabel = new Label
        {
            Text = "Password",
            Dock = DockStyle.Fill,
            ForeColor = Color.FromArgb(73, 80, 87),
            Font = new Font("Segoe UI", 9F, FontStyle.Bold)
        };
        _txtUsername.Dock = DockStyle.Fill;
        _txtUsername.Font = new Font("Segoe UI", 11F);
        _txtUsername.BorderStyle = BorderStyle.FixedSingle;
        _txtPassword.Dock = DockStyle.Fill;
        _txtPassword.Font = new Font("Segoe UI", 11F);
        _txtPassword.BorderStyle = BorderStyle.FixedSingle;
        _txtPassword.UseSystemPasswordChar = true;

        _chkShowPassword.Text = "Show Password";
        _chkShowPassword.AutoSize = true;
        _chkShowPassword.Dock = DockStyle.Fill;
        _chkShowPassword.ForeColor = Color.FromArgb(108, 117, 125);
        _chkShowPassword.Font = new Font("Segoe UI", 9F);
        _chkShowPassword.CheckedChanged += (_, _) =>
        {
            _txtPassword.UseSystemPasswordChar = !_chkShowPassword.Checked;
        };

        _btnLogin.Text = "Login";
        _btnLogin.BackColor = Color.FromArgb(25, 77, 120);
        _btnLogin.ForeColor = Color.White;
        _btnLogin.FlatStyle = FlatStyle.Flat;
        _btnLogin.Font = new Font("Segoe UI", 11F, FontStyle.Bold);
        _btnLogin.Dock = DockStyle.Fill;
        _btnLogin.Cursor = Cursors.Hand;
        _btnLogin.FlatAppearance.BorderSize = 0;
        _btnLogin.Click += LoginButton_Click;

        _lblStatus.Dock = DockStyle.Fill;
        _lblStatus.ForeColor = Color.DarkRed;
        _lblStatus.Text = string.Empty;
        _lblStatus.Font = new Font("Segoe UI", 9F);

        fields.Controls.Add(usernameLabel, 0, 0);
        fields.Controls.Add(_txtUsername, 0, 1);
        fields.Controls.Add(passwordLabel, 0, 2);
        fields.Controls.Add(_txtPassword, 0, 3);
        fields.Controls.Add(_chkShowPassword, 0, 4);
        fields.Controls.Add(_btnLogin, 0, 5);
        fields.Controls.Add(_lblStatus, 0, 6);

        formPanel.Controls.Add(fields);
        formPanel.Controls.Add(formSubtitle);
        formPanel.Controls.Add(formTitle);
        root.Controls.Add(brandPanel, 0, 0);
        root.Controls.Add(formPanel, 1, 0);
        Controls.Add(root);

        AcceptButton = _btnLogin;

        var btnCancel = new Button { Visible = false };
        btnCancel.Click += (_, _) => Application.Exit();
        root.Controls.Add(btnCancel);
        CancelButton = btnCancel;

        _txtUsername.AutoCompleteMode = AutoCompleteMode.SuggestAppend;
        _txtUsername.AutoCompleteSource = AutoCompleteSource.CustomSource;
        var userSources = new AutoCompleteStringCollection();
        userSources.AddRange(new[] { "admin", "cashier", "tech" });
        _txtUsername.AutoCompleteCustomSource = userSources;
    }

    private void LoginButton_Click(object? sender, EventArgs e)
    {
        var username = _txtUsername.Text.Trim();
        var password = _txtPassword.Text;

        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(password))
        {
            _lblStatus.Text = "Username and password are required.";
            return;
        }

        if (DatabaseService.ValidateLogin(username, password, out var role, out var fullName))
        {
            var mainForm = new MainForm(role, fullName);
            mainForm.Show();
            Hide();
            mainForm.FormClosed += (_, _) => Application.Exit();
            return;
        }

        _lblStatus.Text = "Invalid username or password.";
    }
}