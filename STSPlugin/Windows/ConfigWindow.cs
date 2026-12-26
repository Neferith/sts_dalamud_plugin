using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;
using STSPlugin.ConfigDomain;
using STSPlugin.Presentation;
using STSPlugin.Windows.Ui;

namespace STSPlugin.Windows;

/// <summary>Réglages : compte, dés, annonce dans le chat et source des fiches et des règles.</summary>
public class ConfigWindow : StsWindow, IDisposable
{
    private const string BusyReason = "Opération en cours.";
    private const string SignInLabel = "Se connecter";
    private const string SignOutLabel = "Se déconnecter";
    private const float AccountLabelWidth = 130f;
    private const float LabelWidth = 90f;
    private const float ChoiceHeight = 20f;
    private const int AccountMaxLength = 127;
    private const int AddressMaxLength = 255;

    private readonly Plugin _plugin;
    private string _username;
    private string _password;
    private string _address;

    /// <summary>Crée la fenêtre.</summary>
    /// <param name="plugin">Plugin qui porte la configuration et ses opérations.</param>
    public ConfigWindow(Plugin plugin)
        : base("STS — Réglages##sts_config")
    {
        _plugin = plugin;
        _username = plugin.Configuration.PlayerUsername;
        _password = plugin.Configuration.PlayerPassword;
        _address = plugin.Configuration.ApiBaseUrl;

        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(400, 300),
            MaximumSize = new Vector2(800, 1200),
        };
        Size = new Vector2(480, 680);
        SizeCondition = ImGuiCond.FirstUseEver;
    }

    private Widgets Widgets => _plugin.Widgets;

    private Configuration Configuration => _plugin.Configuration;

    private bool UsesSite => Configuration.DataSourceMode == DataSourceMode.Remote;

    /// <inheritdoc/>
    public void Dispose() { }

    /// <inheritdoc/>
    protected override void DrawContent()
    {
        DrawAccount();
        ImGui.Separator();
        DrawRollSource();
        ImGui.Separator();
        DrawAnnouncement();
        ImGui.Separator();
        DrawDataSource();
    }

    // ------------------------------------------------------------------ Compte

    private void DrawAccount()
    {
        Widgets.ColoredText("Compte", UiColors.LabelText);
        if (!UsesSite)
        {
            Widgets.WrappedText(
                "Le compte ne sert qu'avec le site de la guilde.",
                UiColors.MutedText,
                ImGui.GetContentRegionAvail().X);
            return;
        }

        if (_plugin.UsesSiteCharacters)
            DrawSignedIn();
        else
            DrawSignIn();
    }

    private void DrawSignedIn()
    {
        var buttonX = RightX(SignOutLabel);
        Widgets.RowText(
            CharacterListTexts.Source(fromSite: true, _plugin.AuthState.Username),
            UiColors.Text,
            buttonX - ImGui.GetStyle().ItemSpacing.X - ImGui.GetCursorPosX());
        ImGui.SameLine();
        ImGui.SetCursorPosX(buttonX);
        if (Widgets.Button(
                SignOutLabel,
                enabled: !_plugin.IsCharacterOperationRunning,
                disabledReason: BusyReason))
            _plugin.Logout.Execute();
    }

    private void DrawSignIn()
    {
        // Enregistré en quittant le champ, pas à chaque touche.
        DrawRowLabel("Nom", AccountLabelWidth);
        Widgets.TextField(
            "username", ref _username, string.Empty, ImGui.GetContentRegionAvail().X, AccountMaxLength);
        if (ImGui.IsItemDeactivatedAfterEdit())
            _plugin.SaveAccount(_username, _password);

        DrawRowLabel("Mot de passe", AccountLabelWidth);
        Widgets.TextField(
            "password", ref _password, string.Empty, ImGui.GetContentRegionAvail().X, AccountMaxLength, isPassword: true);
        if (ImGui.IsItemDeactivatedAfterEdit())
            _plugin.SaveAccount(_username, _password);

        var isSigningIn = _plugin.SignInOperation.IsBusy;
        if (!isSigningIn && _plugin.AuthState.LastError is { } error)
            Widgets.WrappedText(error, UiColors.Error, ImGui.GetContentRegionAvail().X);

        ImGui.SetCursorPosX(RightX(SignInLabel));
        var isFilled = !string.IsNullOrWhiteSpace(_username) && !string.IsNullOrWhiteSpace(_password);
        if (!Widgets.Button(
                SignInLabel,
                ButtonKind.Primary,
                enabled: isFilled && !isSigningIn,
                disabledReason: isSigningIn ? "Connexion en cours." : "Donnez votre nom et votre mot de passe."))
            return;

        _plugin.SaveAccount(_username, _password);
        _plugin.SignInWithSavedAccount();
    }

    // ------------------------------------------------------------------ Dés

    private void DrawRollSource()
    {
        Widgets.ColoredText("Lancer les dés avec", UiColors.LabelText);
        DrawRollSourceChoice(RollSource.GameRandom, "/random du jeu", "visible par tous");
        DrawRollSourceChoice(RollSource.Internal, "Le plugin", "rapide, non vérifiable");
    }

    private void DrawRollSourceChoice(RollSource source, string label, string hint)
    {
        if (Widgets.Radio("roll_" + source, label, Configuration.RollSource == source))
        {
            Configuration.RollSource = source;
            Configuration.Save();
        }

        ImGui.SameLine();
        Widgets.RowText(hint, UiColors.MutedText, rowHeight: ChoiceHeight);
    }

    // ------------------------------------------------------------------ Chat

    private void DrawAnnouncement()
    {
        Widgets.ColoredText("Annoncer le résultat", UiColors.LabelText);
        var announces = Configuration.EchoToChat;
        if (Widgets.Checkbox("announce", "Écrire le résultat dans le chat", ref announces))
        {
            Configuration.EchoToChat = announces;
            Configuration.Save();
        }

        if (!announces)
            return;

        var channel = ChatChannels.Find(Configuration.ChatChannel);
        DrawRowLabel("Canal", LabelWidth);
        Widgets.Dropdown("channel", channel.Label, UiTheme.Scale(220f), () => DrawChannels(channel));
        ImGui.SameLine();
        Widgets.RowText(channel.Hint, UiColors.MutedText);

        var engine = _plugin.Engine;
        Widgets.Note(
            "preview",
            RollMessage.Preview(engine.CurrentRank.Label, engine.Modifier, engine.LastResult));
    }

    private void DrawChannels(ChatChannel selected)
    {
        foreach (var channel in ChatChannels.All)
        {
            if (!ImGui.Selectable(channel.Label, channel == selected))
                continue;

            Configuration.ChatChannel = channel.Command;
            Configuration.Save();
        }
    }

    // ------------------------------------------------------------------ Source

    private void DrawDataSource()
    {
        Widgets.ColoredText("Source des fiches et des règles", UiColors.LabelText);

        // Changer de source pendant un enregistrement enverrait la fiche au mauvais endroit.
        var isBusy = _plugin.RulesOperation.IsBusy
            || _plugin.SignInOperation.IsBusy
            || _plugin.IsCharacterOperationRunning;
        DrawDataSourceChoice(DataSourceMode.Remote, "Site de la guilde", isBusy);
        DrawDataSourceChoice(DataSourceMode.Local, "Ce PC seulement", isBusy);

        if (UsesSite)
            DrawAddress(isBusy);

        if (Widgets.Button("Recharger les règles", enabled: !isBusy, disabledReason: BusyReason))
            _plugin.ReloadRules();
        ImGui.SameLine();
        DrawRulesStatus();
    }

    private void DrawDataSourceChoice(DataSourceMode mode, string label, bool isBusy)
    {
        if (Widgets.Radio(
                "source_" + mode,
                label,
                Configuration.DataSourceMode == mode,
                enabled: !isBusy,
                disabledReason: BusyReason))
            _plugin.ChangeDataSourceMode(mode);
    }

    private void DrawAddress(bool isBusy)
    {
        DrawRowLabel("Adresse", LabelWidth);
        ImGui.BeginDisabled(isBusy);
        try
        {
            Widgets.TextField(
                "address", ref _address, "https://…", ImGui.GetContentRegionAvail().X, AddressMaxLength);
        }
        finally
        {
            ImGui.EndDisabled();
        }

        if (!ImGui.IsItemDeactivatedAfterEdit())
            return;

        _address = _address.Trim();
        if (_address.Length == 0)
            _address = Configuration.ApiBaseUrl;
        else
            _plugin.ChangeSiteAddress(_address);
    }

    private void DrawRulesStatus()
    {
        var width = ImGui.GetContentRegionAvail().X;
        if (_plugin.RulesOperation.IsBusy)
        {
            Widgets.RowText("Chargement…", UiColors.MutedText, width);
            return;
        }

        if (_plugin.RulesOperation.Error is { } error)
        {
            Widgets.RowText(error, UiColors.Error, width);
            return;
        }

        var (text, tone) = RulesStatus.Describe(UsesSite, _plugin.RulesOrigin);
        Widgets.RowText(text, UiColors.For(tone), width);
    }

    // ------------------------------------------------------------------ Mise en page

    private void DrawRowLabel(string label, float width)
    {
        var x = ImGui.GetCursorPosX();
        Widgets.RowText(label, UiColors.LabelText);
        ImGui.SameLine();
        ImGui.SetCursorPosX(x + UiTheme.Scale(width));
    }

    private static float RightX(string buttonLabel)
        => ImGui.GetCursorPosX() + ImGui.GetContentRegionAvail().X - Widgets.ButtonWidth(buttonLabel);
}
