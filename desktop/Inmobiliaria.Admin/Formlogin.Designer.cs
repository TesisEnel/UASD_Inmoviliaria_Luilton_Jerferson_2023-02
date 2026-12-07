namespace Inmobiliaria.Admin;

partial class Formlogin
{
    /// <summary>
    ///  Required designer variable.
    /// </summary>
    private System.ComponentModel.IContainer components = null;

    /// <summary>
    ///  Clean up any resources being used.
    /// </summary>
    /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
    protected override void Dispose(bool disposing)
    {
        if (disposing && (components != null))
        {
            components.Dispose();
        }
        base.Dispose(disposing);
    }

    #region Windows Form Designer generated code

    /// <summary>
    ///  Required method for Designer support - do not modify
    ///  the contents of this method with the code editor.
    /// </summary>
    private void InitializeComponent()
    {
        label1 = new Label();
        textBox1 = new TextBox();
        textBox2 = new TextBox();
        label2 = new Label();
        button1 = new Button();
        comboBox1 = new ComboBox();
        label3 = new Label();
        SuspendLayout();
        // 
        // label1
        // 
        label1.AutoSize = true;
        label1.Location = new Point(42, 124);
        label1.Name = "label1";
        label1.Size = new Size(43, 15);
        label1.TabIndex = 0;
        label1.Text = "Correo";
        // 
        // textBox1
        // 
        textBox1.Location = new Point(40, 151);
        textBox1.MaxLength = 254;
        textBox1.Name = "textBox1";
        textBox1.Size = new Size(346, 23);
        textBox1.TabIndex = 1;
        // 
        // textBox2
        // 
        textBox2.Location = new Point(42, 220);
        textBox2.MaxLength = 128;
        textBox2.Name = "textBox2";
        textBox2.Size = new Size(346, 23);
        textBox2.TabIndex = 2;
        textBox2.UseSystemPasswordChar = true;
        // 
        // label2
        // 
        label2.AutoSize = true;
        label2.Location = new Point(42, 194);
        label2.Name = "label2";
        label2.Size = new Size(67, 15);
        label2.TabIndex = 3;
        label2.Text = "Contraseña";
        // 
        // button1
        // 
        button1.BackColor = Color.FromArgb(35, 74, 59);
        button1.FlatAppearance.BorderSize = 0;
        button1.FlatStyle = FlatStyle.Flat;
        button1.ForeColor = Color.White;
        button1.Location = new Point(42, 276);
        button1.Name = "button1";
        button1.Size = new Size(346, 42);
        button1.TabIndex = 4;
        button1.Text = "Iniciar sesión";
        button1.UseVisualStyleBackColor = false;
        button1.Click += button1_Click;
        // 
        // comboBox1
        // 
        comboBox1.FormattingEnabled = true;
        comboBox1.Location = new Point(799, 225);
        comboBox1.Name = "comboBox1";
        comboBox1.Size = new Size(346, 23);
        comboBox1.TabIndex = 5;
        comboBox1.TabStop = false;
        comboBox1.Visible = false;
        // 
        // label3
        // 
        label3.AutoSize = true;
        label3.Font = new Font("Segoe UI", 22F, FontStyle.Bold);
        label3.Location = new Point(40, 48);
        label3.Name = "label3";
        label3.Size = new Size(328, 41);
        label3.TabIndex = 6;
        label3.Text = "Acceso administrativo";
        // 
        // Formlogin
        // 
        AutoScaleDimensions = new SizeF(7F, 15F);
        AutoScaleMode = AutoScaleMode.Font;
        BackColor = Color.FromArgb(248, 249, 244);
        ClientSize = new Size(430, 370);
        Controls.Add(label3);
        Controls.Add(comboBox1);
        Controls.Add(button1);
        Controls.Add(label2);
        Controls.Add(textBox2);
        Controls.Add(textBox1);
        Controls.Add(label1);
        ForeColor = Color.FromArgb(30, 59, 50);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        Name = "Formlogin";
        StartPosition = FormStartPosition.CenterScreen;
        Text = "Inmobiliaria · Administración";
        ResumeLayout(false);
        PerformLayout();
    }

    #endregion

    private Label label1;
    private TextBox textBox1;
    private TextBox textBox2;
    private Label label2;
    private Button button1;
    private ComboBox comboBox1;
    private Label label3;
}
