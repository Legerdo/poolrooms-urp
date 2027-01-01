# Runs a player inside a host window that can never become the active window and stays behind all others,
# so the person at the PC keeps keyboard, mouse and screen. Dot-source, then: $p = Start-Quiet $exe $arguments $width $height ; Invoke-QuietPump in every wait loop.
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
Add-Type -ReferencedAssemblies System.Windows.Forms, System.Drawing -TypeDefinition @"
using System; using System.Runtime.InteropServices; using System.Windows.Forms; using System.Drawing;
public sealed class QuietHost : Form {
  [DllImport("user32")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int hh, uint flags);
  [DllImport("user32")] static extern IntPtr GetForegroundWindow();
  [DllImport("user32")] static extern uint GetWindowThreadProcessId(IntPtr h, out int pid);
  [DllImport("user32")] static extern bool SetProcessDPIAware();
  public static int ForegroundPid() { int p; GetWindowThreadProcessId(GetForegroundWindow(), out p); return p; }
  public static void Aware() { SetProcessDPIAware(); }
  protected override bool ShowWithoutActivation { get { return true; } }
  protected override CreateParams CreateParams { get { var c = base.CreateParams; c.ExStyle |= 0x08000000 | 0x00000080; return c; } }   // NOACTIVATE, TOOLWINDOW
  protected override void WndProc(ref Message m) { if (m.Msg == 0x21) { m.Result = (IntPtr)4; return; } base.WndProc(ref m); }              // a click does not activate it either
  public QuietHost(int w, int h) { FormBorderStyle = FormBorderStyle.None; StartPosition = FormStartPosition.Manual; BackColor = Color.Black; Bounds = new Rectangle(0, 0, w, h); MinimumSize = MaximumSize = Size.Empty; }
  public void Back(int w, int h) { SetWindowPos(Handle, (IntPtr)1, 0, 0, w, h, 0x0010); }
}
"@
[QuietHost]::Aware()
function Start-Quiet([string]$Exe, [string]$Arguments, [int]$Width, [int]$Height) {
  $script:quiet = New-Object QuietHost $Width, $Height; $script:quiet.Show(); $script:quiet.Back($Width, $Height); [Windows.Forms.Application]::DoEvents()
  $i = New-Object Diagnostics.ProcessStartInfo $Exe, "-parentHWND $($script:quiet.Handle.ToInt64()) $Arguments"; $i.UseShellExecute = $false; $i.WorkingDirectory = Split-Path $Exe; $p = [Diagnostics.Process]::Start($i); [void]$p.Handle; $p
}
function Invoke-QuietPump { [Windows.Forms.Application]::DoEvents() }
