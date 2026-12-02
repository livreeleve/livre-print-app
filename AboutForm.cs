using System.Diagnostics;

namespace LivrePrintAgent;

/// <summary>Janela "Sobre": versão e informações do agente e de quem o desenvolve.</summary>
public sealed class AboutForm : Form
{
    public const string Developer = "Livre e Leve";
    public const string Website = "https://livreeleve.com.br";

    public AboutForm(AgentConfig config, Icon? icon)
    {
        Text = $"Sobre — {AgentApi.AppName}";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(440, 330);
        if (icon is not null) Icon = icon;

        var title = new Label
        {
            Text = AgentApi.AppName,
            Font = new Font(Font.FontFamily, 14f, FontStyle.Bold),
            AutoSize = true,
            Location = new Point(20, 16),
        };

        var version = new Label { Text = $"Versão {Updater.CurrentVersionText}", AutoSize = true, Location = new Point(22, 48) };

        var details = new TextBox
        {
            Multiline = true,
            ReadOnly = true,
            BorderStyle = BorderStyle.FixedSingle,
            BackColor = SystemColors.Window,
            Location = new Point(20, 80),
            Size = new Size(400, 170),
            Text = string.Join(Environment.NewLine,
                $"Desenvolvido por: {Developer}",
                $"Site: {Website}",
                $"Repositório: github.com/{config.UpdateRepository}",
                string.Empty,
                $"Computador: {Environment.MachineName}",
                $"Porta local: {config.Port}",
                $"Sistema: {Environment.OSVersion.VersionString}",
                $".NET: {Environment.Version}",
                string.Empty,
                $"Configuração: {AgentConfig.ConfigPath}",
                $"Logs: {Log.Directory}"),
        };

        var logs = new Button { Text = "Abrir logs", Location = new Point(20, 270), Size = new Size(110, 30) };
        logs.Click += (_, _) => Open(Log.Directory);

        var site = new Button { Text = "Abrir site", Location = new Point(140, 270), Size = new Size(110, 30) };
        site.Click += (_, _) => Open(Website);

        var close = new Button { Text = "Fechar", DialogResult = DialogResult.OK, Location = new Point(310, 270), Size = new Size(110, 30) };

        Controls.AddRange(new Control[] { title, version, details, logs, site, close });
        AcceptButton = close;
        CancelButton = close;
    }

    private static void Open(string path)
    {
        try
        {
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            Log.Error($"Não foi possível abrir {path}: {ex.Message}");
        }
    }
}
