using Adw;
using GObject;
using Gtk;
using JellyTune.Shared.Controls;
using JellyTune.Shared.Enums;
using JellyTune.Shared.Events;
using JellyTune.Shared.Models;
using JellyTune.Shared.Services;
using AlertDialog = Adw.AlertDialog;
using Dialog = Adw.Dialog;
using Spinner = Adw.Spinner;

namespace JellyTune.Gnome.Views;


[Subclass<PreferencesDialog>(qualifiedName: "JellyTunePreferencesView")]
[Template<AssemblyResource>("JellyTune.Gnome.Blueprints.preferences.ui")]
public partial class PreferencesView
{
    private PreferencesController _controller;
    
    private DownloadsController _downloadsController;
    private DownloadsView _downloadsView;
    
    private AccountController  _accountController;
    private AccountView _accountView;
    
    [Connect] private PreferencesPage _preferencesPage1;

    [Connect] private SwitchRow _showPlayingAlbumBackground;
    [Connect] private SwitchRow _cacheList;
    [Connect] private SwitchRow _cacheArtwork;
    [Connect] private SwitchRow _showListSeparator;
    [Connect] private ToggleGroup _seekBar;
    [Connect] private SwitchRow _showVolume;
    [Connect] private SwitchRow _showPlayingAlbum;
    [Connect] private SwitchRow _showLyrics;
    [Connect] private SwitchRow _showLyricPosition;
    [Connect] private SwitchRow _showFavorite;
    [Connect] private SwitchRow _showMixOfFavorites;
    [Connect] private SwitchRow _closeWindowToBackground;
    [Connect] private SwitchRow _allowRemoteControl;
    [Connect] private ActionRow _downloadedTracks;
    [Connect] private Button _downloadedTracksView;
    [Connect] private Button _downloadedTracksDelete;
    [Connect] private ActionRow _requestRescan;
    [Connect] private Button _requestRescanButton;
    [Connect] private Stack _requestRescanStack;
    [Connect] private Label _requestRescanLabel;
    [Connect] private Spinner _requestRescanSpinner;
    
    private void CloseAttempt(Dialog sender, EventArgs args)
    {
        // We need to validate account so application won't break
        if (_accountController.IsValid)
        {
            var configuration = _controller.ConfigurationService.Get();
            configuration.ShowAlbumAsBackground = _showPlayingAlbumBackground.GetActive();
            configuration.CacheListData = _cacheList.GetActive();
            configuration.CacheAlbumArt = _cacheArtwork.GetActive();
            configuration.ShowListSeparator = _showListSeparator.GetActive();
            configuration.ShowLyrics = _showLyrics.GetActive();
            configuration.ShowSeekBar = _seekBar.GetActiveName() == "none" ? 0 : _seekBar.GetActiveName() == "icon" ? 1 : 2;
            configuration.ShowVolume = _showVolume.GetActive();
            configuration.ShowCurrentAlbum = _showPlayingAlbum.GetActive();
            configuration.ShowLyricHighlight = _showLyricPosition.GetActive();
            configuration.CloseWindowToBackground = _closeWindowToBackground.GetActive();
            configuration.AllowRemoteControl = _allowRemoteControl.GetActive();
            configuration.ShowFavoriteOnTrack = _showFavorite.GetActive();
            configuration.ShowMixOfFavorites = _showMixOfFavorites.GetActive();
            
            configuration.ServerUrl = _accountController.ServerUrl ?? string.Empty;
            configuration.Username = _accountController.Username ?? string.Empty;
            configuration.Password = _accountController.Password;
            configuration.CollectionId = _accountController.CollectionId != null ? _accountController.CollectionId.Value.ToString() : throw new NullReferenceException("This should never happen!");
            configuration.PlaylistCollectionId = _accountController.PlaylistCollectionId?.ToString();
            
            _controller.ConfigurationService.Set(configuration);
            _controller.ConfigurationService.Save();
            ForceClose();
        }
        else
        {
            var alert = PreferencesAlert.NewWithValues();
            alert.Present(this);
            alert.OnResponse += AlertOnResponse;
        }
    }

    private void AlertOnResponse(AlertDialog sender, AlertDialog.ResponseSignalArgs args)
    {
        if (args.Response == "close")
        {
            _controller.JellyTuneApiService.SetServer(_controller.ConfigurationService.Get().ServerUrl);
            ForceClose();
        }
    }

    public static PreferencesView NewWithValues(PreferencesController controller, IConfigurationService configurationService, IJellyTuneApiService jellyTuneApiService, IDownloadService downloadService)
    {
        var obj = NewWithProperties([]);
        obj._controller = controller;
        obj.InitializeController();
        return obj;
    }
    
    private void InitializeController()
    {
        _controller.OnRescanUpdated += ControllerOnRescanUpdated;
        _accountController = new AccountController(_controller.ConfigurationService, _controller.JellyTuneApiService);
        _accountView =  AccountView.NewWithValues(_accountController, true);
        _preferencesPage1.Insert(_accountView, 0);
        _accountController.OnConfigurationLoaded += AccountControllerOnConfigurationLoaded;
        
        _downloadsController = new DownloadsController(_controller.ConfigurationService, _controller.JellyTuneApiService, _controller.DownloadService);
        _downloadsView = DownloadsView.NewWithValues(_downloadsController);
        _downloadsView.OnClosed += DownloadsViewOnClosed;
        
        _downloadedTracksView.OnClicked += DownloadedTracksViewOnClicked;
        _downloadedTracksDelete.OnClicked += DownloadedTracksDeleteOnClicked;
        
        _requestRescanButton.OnClicked += RequestRescanRequestOnClicked;
        
        _controller.DownloadService.OnDownloadProgressChanged += DownloadServiceOnDownloadProgressChanged;
        OnCloseAttempt += CloseAttempt;
    }

    public void PresentPreferences(Widget parent)
    {
        Present(parent);
        
        var configuration =  _controller.ConfigurationService.Get();
        _accountController.OpenConfiguration(configuration, StartupState.Finished);
        _showPlayingAlbumBackground.SetActive(configuration.ShowAlbumAsBackground);
        _cacheList.SetActive(configuration.CacheListData);
        _cacheArtwork.SetActive(configuration.CacheAlbumArt);
        _showListSeparator.SetActive(configuration.ShowListSeparator);
        _showLyricPosition.SetActive(configuration.ShowLyricHighlight);
        _closeWindowToBackground.SetActive(configuration.CloseWindowToBackground);
        _allowRemoteControl.SetActive(configuration.AllowRemoteControl);
        _showFavorite.SetActive(configuration.ShowFavoriteOnTrack);
        _showLyrics.SetActive(configuration.ShowLyrics);
        _seekBar.SetActiveName(configuration.ShowSeekBar == 0 ? "none" : configuration.ShowSeekBar == 1 ? "icon" : "always");
        _showVolume.SetActive(configuration.ShowVolume);
        _showPlayingAlbum.SetActive(configuration.ShowCurrentAlbum);
        _showMixOfFavorites.SetActive(configuration.ShowMixOfFavorites);
        CalculateDownloadedTracks();
        
        // Download in progress, disable account changes
        if (_controller.DownloadService.IsDownloading() || _controller.IsRescanning())
        {
            SetAccountSensitive(false);
        }
        
        
        
        _ = CheckForRescan();
    }

    private void SetAccountSensitive(bool sensitive)
    {
        _accountView.SetSensitive(sensitive);
    }
    
    private async Task CheckForRescan()
    {
        var info = await _controller.JellyTuneApiService.CheckLibraryRescanStatus(CancellationToken.None);
        UpdateRescanActionRow(info);
    }
    
    private void UpdateRescanActionRow(RescanInfo? info)
    {
        if (info?.IsRunning == false)
        {
            _requestRescanButton.SetSensitive(true);
            _requestRescanStack.SetVisibleChild(_requestRescanLabel);
            _requestRescan.SetSubtitle(string.Empty);
        }
        else
        {
            if (_requestRescanStack.GetVisibleChild() == _requestRescanLabel)
                _requestRescanStack.SetVisibleChild(_requestRescanSpinner);
            
            _requestRescan.SetSubtitle($"Scanning: {info?.Progress:F0}%");
        }
    }
    
    private void ControllerOnRescanUpdated(object? sender, RescanArgs e)
    {
        UpdateRescanActionRow(e.Info);
    }

    private void RequestRescanRequestOnClicked(Button sender, EventArgs args)
    {
        SetAccountSensitive(false);
        sender.SetSensitive(false);
        _requestRescanStack.SetVisibleChild(_requestRescanSpinner);
        _controller.RequestRescan();
    }

    private void DownloadsViewOnClosed(Dialog sender, EventArgs args)
    {
        CalculateDownloadedTracks();
    }

    private void DownloadedTracksDeleteOnClicked(Button sender, EventArgs args)
    {
        var alert = DownloadDeleteAlert.NewWithValues();
        alert.OnResponse += (dialog, signalArgs) =>
        {
            if (signalArgs.Response == "delete")
            {
                _controller.DownloadService.DeleteAll();
                CalculateDownloadedTracks();
            }
        };
        
        alert.Present(this);
    }

    private void DownloadedTracksViewOnClicked(Button sender, EventArgs args)
    {
        _ = _downloadsController.UpdateDownloadsAsync();
        _downloadsView.OpenView(this);
    }

    private void CalculateDownloadedTracks(bool sensitive = true)
    {
        var downloadedTrackSize = _controller.DownloadService.GetDownloadedTrackSize();
        _downloadedTracks.SetSubtitle($"{_controller.DownloadService.GetHumanReadableSize(downloadedTrackSize)} on the device");

        if (sensitive)
        {
            _downloadedTracksView.SetSensitive(downloadedTrackSize > 0);
            _downloadedTracksDelete.SetSensitive(downloadedTrackSize > 0);
        }
    }

    private void DownloadServiceOnDownloadProgressChanged(object? sender, DownloadArgs e)
    {
        // Enables changing account when downloads are in progress
        if (!e.ParentId.HasValue)
        {
            if (!_controller.IsRescanning())
            {
                SetAccountSensitive(true);
            }
        }
        else
        {
            CalculateDownloadedTracks(false);
        }
    }

    private void AccountControllerOnConfigurationLoaded(object? sender, AccountArgs e)
    {
        _ = _accountView.UpdateCollections();
    }

    public override void Dispose()
    {
        OnCloseAttempt -= CloseAttempt;
        _controller.DownloadService.OnDownloadProgressChanged -= DownloadServiceOnDownloadProgressChanged;
        base.Dispose();
    }
}