using System;
using System.Globalization;
using System.Windows;
using BassRelay.Models;
using Localization = BassRelay.Services.Localization;

namespace BassRelay.UI;

public partial class ControlSettingsWindow : Window
{
    private readonly AppSettings _settings;

    public bool Applied { get; private set; }

    public ControlSettingsWindow(AppSettings settings)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        InitializeComponent();
        ControlApiEnabledBox.IsChecked = settings.ControlApiEnabled;
        ControlApiPortBox.Text = settings.ControlApiPort.ToString(CultureInfo.InvariantCulture);
        MaxGainPercentBox.Text = settings.MaxGainPercent.ToString(CultureInfo.InvariantCulture);
    }

    private void CancelClicked(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }

    private void SaveClicked(object sender, RoutedEventArgs e)
    {
        if (!int.TryParse(ControlApiPortBox.Text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int port) &&
            !int.TryParse(ControlApiPortBox.Text.Trim(), NumberStyles.Integer, CultureInfo.CurrentCulture, out port))
        {
            ShowError(Localization.Text("ControlApiPortInvalid"));
            return;
        }
        if (port is < 1 or > 65535)
        {
            ShowError(Localization.Text("ControlApiPortInvalid"));
            return;
        }

        if (!int.TryParse(MaxGainPercentBox.Text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int maxPercent) &&
            !int.TryParse(MaxGainPercentBox.Text.Trim(), NumberStyles.Integer, CultureInfo.CurrentCulture, out maxPercent))
        {
            ShowError(Localization.Text("MaxGainPercentInvalid"));
            return;
        }
        if (maxPercent is < SettingsNormalizer.DefaultMaxGainPercent or > SettingsNormalizer.AbsoluteMaxGainPercent)
        {
            ShowError(Localization.Text("MaxGainPercentInvalid"));
            return;
        }

        _settings.ControlApiEnabled = ControlApiEnabledBox.IsChecked == true;
        _settings.ControlApiPort = port;
        _settings.MaxGainPercent = maxPercent;
        Applied = true;
        DialogResult = true;
        Close();
    }

    private void ShowError(string message)
    {
        ErrorLabel.Text = message;
        ErrorLabel.Visibility = Visibility.Visible;
    }
}
