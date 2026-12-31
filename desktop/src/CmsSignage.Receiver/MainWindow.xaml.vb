Imports System
Imports System.Collections.Generic
Imports System.IO
Imports System.Runtime.InteropServices
Imports System.Threading
Imports System.Threading.Tasks
Imports System.Windows
Imports System.Windows.Controls
Imports System.Windows.Input
Imports System.Windows.Media
Imports System.Windows.Threading
Imports CmsSignage.Core
Imports CmsSignage.Rendering

Partial Public Class MainWindow
    Inherits Window

    Private Const ES_CONTINUOUS As UInteger = 2147483648UI
    Private Const ES_DISPLAY_REQUIRED As UInteger = 2UI

    <DllImport("kernel32.dll", SetLastError:=True)>
    Private Shared Function SetThreadExecutionState(esFlags As UInteger) As UInteger
    End Function

    Private _settings As DeviceSettings
    Private _hub As HubClient
    Private _renderer As SignageRenderer
    Private _bundle As Bundle
    Private _index As Integer = 0
    Private _mode As String = "none"
    Private _isFullscreen As Boolean = True
    Private _lastLocalWrite As DateTime = DateTime.MinValue

    Private _cts As CancellationTokenSource
    Private _loopsStarted As Boolean = False

    Private ReadOnly _playTimer As New DispatcherTimer()
    Private ReadOnly _hideTimer As New DispatcherTimer()
    Private ReadOnly _localTimer As New DispatcherTimer()
    Private ReadOnly _toastTimer As New DispatcherTimer()

    Public Sub New()
        InitializeComponent()
        Try
            Setup()
        Catch ex As Exception
            MessageBox.Show("CmsSignage Receiver failed to start:" & vbCrLf & ex.Message, "CmsSignage", MessageBoxButton.OK, MessageBoxImage.Error)
        End Try
    End Sub

    Private Sub WireEvents()
        AddHandler Me.MouseMove, AddressOf Window_MouseMove
        AddHandler Me.PreviewKeyDown, AddressOf Window_PreviewKeyDown
        AddHandler btnConnectWelcome.Click, AddressOf BtnConnectWelcome_Click
        AddHandler btnConnectTop.Click, AddressOf BtnConnectTop_Click
        AddHandler txtHubWelcome.KeyDown, AddressOf TxtHub_KeyDown
        AddHandler txtHubTop.KeyDown, AddressOf TxtHub_KeyDown
        AddHandler btnDemoWelcome.Click, AddressOf BtnDemoWelcome_Click
        AddHandler btnFullscreenWelcome.Click, AddressOf BtnFullscreenWelcome_Click
        AddHandler btnFullscreenTop.Click, AddressOf BtnFullscreenTop_Click
        AddHandler btnSaveDeviceName.Click, AddressOf BtnSaveDeviceName_Click
        AddHandler btnReload.Click, AddressOf BtnReload_Click
        AddHandler btnExitApp.Click, AddressOf BtnExitApp_Click
        AddHandler Me.Closing, AddressOf MainWindow_Closing
    End Sub

    Private Sub Setup()
        WireEvents()
        _settings = LocalStore.EnsureSettings()
        _cts = New CancellationTokenSource()

        _renderer = New SignageRenderer()
        playerViewbox.Child = _renderer

        txtPairingCode.Text = LocalStore.PairingCode(_settings)
        txtWelcomeDevice.Text = "Device: " & _settings.DeviceName
        txtWelcomeDeviceId.Text = "ID: " & _settings.DeviceId
        txtDeviceName.Text = _settings.DeviceName
        txtHubWelcome.Text = _settings.HubUrl
        txtHubTop.Text = _settings.HubUrl
        _lastLocalWrite = LocalStore.SharedPublishedLastWrite()

        _playTimer.Interval = TimeSpan.FromSeconds(10)
        AddHandler _playTimer.Tick, AddressOf PlayTimer_Tick

        _hideTimer.Interval = TimeSpan.FromSeconds(4)
        AddHandler _hideTimer.Tick, Sub(s, e) HideControls()

        _localTimer.Interval = TimeSpan.FromSeconds(2)
        AddHandler _localTimer.Tick, AddressOf LocalTimer_Tick

        _toastTimer.Interval = TimeSpan.FromSeconds(3.2)
        AddHandler _toastTimer.Tick, Sub(s, e)
                                         _toastTimer.Stop()
                                         toastBorder.Opacity = 0
                                     End Sub

        AddHandler Me.TouchMove, AddressOf Window_TouchMove
        KeepScreenOn()
        PokeControls()
        StartupAsync()
    End Sub

    Private Async Sub StartupAsync()
        Dim connected As Boolean = False
        If Not String.IsNullOrWhiteSpace(_settings.HubUrl) Then
            connected = Await ConnectHubAsync(_settings.HubUrl)
        End If
        If Not connected Then
            If Not ApplyCachedFallback() Then
                ShowWelcome(True)
                SetConn("demo", "Waiting for content…")
            End If
        End If
        _localTimer.Start()
    End Sub

    Private Function ApplyCachedFallback() As Boolean
        Try
            Dim cached = LocalStore.LoadReceiverCache()
            If cached IsNot Nothing AndAlso cached.Layouts IsNot Nothing AndAlso cached.Layouts.Count > 0 Then
                _mode = "local"
                ApplyBundle(cached, "offline cache")
                Return True
            End If
        Catch
        End Try
        Try
            Dim sharedBundle = LocalStore.LoadSharedPublished()
            If sharedBundle IsNot Nothing AndAlso sharedBundle.Layouts IsNot Nothing AndAlso sharedBundle.Layouts.Count > 0 Then
                _mode = "local"
                ApplyBundle(sharedBundle, "same-PC Sender")
                Return True
            End If
        Catch
        End Try
        Return False
    End Function

    ' ---------------- Hub connection ----------------

    Private Async Function ConnectHubAsync(rawUrl As String) As Task(Of Boolean)
        Dim url = HubClient.NormalizeUrl(rawUrl)
        If String.IsNullOrEmpty(url) Then
            Toast("Enter the hub IP first, e.g. http://192.168.1.10:8080", True)
            Return False
        End If
        _settings.HubUrl = url
        LocalStore.SaveSettings(_settings)
        txtHubWelcome.Text = url
        txtHubTop.Text = url
        If _hub Is Nothing Then _hub = New HubClient(url) Else _hub.BaseUrl = url

        SetConn("connecting", "Connecting to " & url & " …")
        Dim ok As Boolean = False
        Try
            ok = Await _hub.HealthAsync()
        Catch
            ok = False
        End Try
        If Not ok Then
            SetConn("demo", "Hub unreachable — local mode")
            offlineBadge.Visibility = Visibility.Visible
            Toast("Hub unreachable at " & url & " — showing last content if available.", True)
            Return False
        End If

        _mode = "hub"
        SetConn("hub", "Connected • " & url)
        offlineBadge.Visibility = Visibility.Collapsed
        Toast("Connected to hub " & url, False)
        StartBackgroundLoops()
        Try
            Dim bundle = Await _hub.GetPublishedAsync()
            If bundle IsNot Nothing AndAlso bundle.Layouts IsNot Nothing AndAlso bundle.Layouts.Count > 0 Then
                ApplyBundle(bundle, "hub")
            Else
                ShowWelcome(True)
                Toast("Connected — no content published yet. Publish from the Sender app.", True)
            End If
        Catch ex As Exception
            Toast("Connected, but could not load content: " & ex.Message, True)
            If Not ApplyCachedFallback() Then ShowWelcome(True)
        End Try
        Return True
    End Function

    Private Sub StartBackgroundLoops()
        If _loopsStarted Then Return
        _loopsStarted = True
        HeartbeatLoop()
        SubscribeLoop()
    End Sub

    Private Async Sub HeartbeatLoop()
        While Not _cts.IsCancellationRequested
            Try
                If _mode = "hub" AndAlso _hub IsNot Nothing Then
                    Dim info As New ReceiverInfo()
                    info.Id = _settings.DeviceId
                    info.Name = _settings.DeviceName
                    info.Code = LocalStore.PairingCode(_settings)
                    info.Ua = "CmsSignage Receiver (Windows, VB.NET)"
                    Await _hub.HeartbeatAsync(info)
                    offlineBadge.Visibility = Visibility.Collapsed
                End If
            Catch
                If _mode = "hub" Then offlineBadge.Visibility = Visibility.Visible
            End Try
            Try
                Await Task.Delay(15000, _cts.Token)
            Catch
                Exit While
            End Try
        End While
    End Sub

    Private Async Sub SubscribeLoop()
        While Not _cts.IsCancellationRequested
            Try
                If _hub IsNot Nothing Then
                    Await _hub.SubscribeEventsAsync(_cts.Token, AddressOf OnHubEvent)
                End If
            Catch
            End Try
            If _cts.IsCancellationRequested Then Exit While
            Try
                Await Task.Delay(3000, _cts.Token)
            Catch
                Exit While
            End Try
        End While
    End Sub

    Private Sub OnHubEvent(payload As String)
        If payload Is Nothing Then Return
        If payload.Contains("published") Then
            Try
                Me.Dispatcher.Invoke(New Action(AddressOf HandlePublishedPush))
            Catch
            End Try
        End If
    End Sub

    Private Async Sub HandlePublishedPush()
        If _hub Is Nothing Then Return
        Try
            Dim bundle = Await _hub.GetPublishedAsync()
            separationGuard()
            ApplyBundle(bundle, "hub push")
        Catch
        End Try
    End Sub

    Private Sub separationGuard()
        ' (kept intentionally empty — placeholder for future push de-duplication)
    End Sub

    Private Sub LocalTimer_Tick(sender As Object, e As EventArgs)
        Try
            Dim written = LocalStore.SharedPublishedLastWrite()
            If written <> DateTime.MinValue AndAlso written > _lastLocalWrite Then
                _lastLocalWrite = written
                Dim bundle = LocalStore.LoadSharedPublished()
                If bundle IsNot Nothing AndAlso bundle.Layouts IsNot Nothing AndAlso bundle.Layouts.Count > 0 Then
                    If _mode <> "hub" Then _mode = "local"
                    ApplyBundle(bundle, "same-PC Sender")
                End If
            End If
        Catch
        End Try
    End Sub

    ' ---------------- Playback ----------------

    Private Sub ApplyBundle(bundle As Bundle, source As String)
        ApplyBundle(bundle, source, False)
    End Sub

    Private Sub ApplyBundle(bundle As Bundle, source As String, force As Boolean)
        If bundle Is Nothing OrElse bundle.Layouts Is Nothing OrElse bundle.Layouts.Count = 0 Then
            ShowWelcome(True)
            Return
        End If
        If Not force AndAlso _bundle IsNot Nothing AndAlso _bundle.PublishedAt.HasValue AndAlso
           bundle.PublishedAt.HasValue AndAlso _bundle.PublishedAt.Value = bundle.PublishedAt.Value AndAlso
           welcomePanel.Visibility = Visibility.Collapsed Then
            Return
        End If
        _bundle = bundle
        _index = 0
        Try
            LocalStore.SaveReceiverCache(bundle)
        Catch
        End Try
        ShowWelcome(False)
        PlayCurrent()
        Toast("Content updated (" & source & ")", False)
    End Sub

    Private Sub PlayCurrent()
        If _bundle Is Nothing OrElse _bundle.Layouts Is Nothing OrElse _bundle.Layouts.Count = 0 Then
            ShowWelcome(True)
            Return
        End If
        Dim count = _bundle.Layouts.Count
        _index = ((_index Mod count) + count) Mod count
        Dim layout = _bundle.Layouts(_index)
        _renderer.LoadLayout(layout, _bundle.MediaDictionary())
        txtNowPlaying.Text = layout.Name & "  •  " & CInt(layout.Duration).ToString() & "s  (" & (_index + 1).ToString() & "/" & count.ToString() & ")"
        _playTimer.Stop()
        _playTimer.Interval = TimeSpan.FromSeconds(Math.Max(1, layout.Duration))
        _playTimer.Start()
    End Sub

    Private Sub PlayTimer_Tick(sender As Object, e As EventArgs)
        _index += 1
        PlayCurrent()
    End Sub

    Private Sub ShowWelcome(show As Boolean)
        welcomePanel.Visibility = If(show, Visibility.Visible, Visibility.Collapsed)
        If show Then _playTimer.Stop()
    End Sub

    ' ---------------- UI helpers ----------------

    Private Sub SetConn(mode As String, text As String)
        If mode = "hub" Then
            connDot.Fill = Brushes.LimeGreen
        ElseIf mode = "connecting" Then
            connDot.Fill = Brushes.Orange
        Else
            connDot.Fill = Brushes.DarkOrange
        End If
        txtConnStatus.Text = text
    End Sub

    Private Sub Toast(message As String, isError As Boolean)
        txtToast.Text = message
        toastBorder.BorderBrush = If(isError, Brushes.Firebrick, Brushes.SeaGreen)
        toastBorder.Opacity = 1
        _toastTimer.Stop()
        _toastTimer.Start()
    End Sub

    Private Sub PokeControls()
        controlBar.Visibility = Visibility.Visible
        Mouse.OverrideCursor = Nothing
        _hideTimer.Stop()
        _hideTimer.Start()
    End Sub

    Private Sub HideControls()
        controlBar.Visibility = Visibility.Collapsed
        If welcomePanel.Visibility <> Visibility.Visible Then
            Mouse.OverrideCursor = Cursors.None
        End If
    End Sub

    Private Sub Window_MouseMove(sender As Object, e As MouseEventArgs)
        PokeControls()
    End Sub

    Private Sub Window_TouchMove(sender As Object, e As TouchEventArgs)
        PokeControls()
    End Sub

    Private Sub Window_PreviewKeyDown(sender As Object, e As KeyEventArgs)
        If e.Key = Key.Escape Then
            If _isFullscreen Then ExitFullscreen() Else PokeControls()
            e.Handled = True
        ElseIf e.Key = Key.F11 Then
            ToggleFullscreen()
            e.Handled = True
        ElseIf e.Key = Key.F5 Then
            ReloadCurrent()
            e.Handled = True
        End If
    End Sub

    Private Sub KeepScreenOn()
        Try
            SetThreadExecutionState(ES_CONTINUOUS Or ES_DISPLAY_REQUIRED)
        Catch
        End Try
    End Sub

    Private Sub AllowScreenSleep()
        Try
            SetThreadExecutionState(ES_CONTINUOUS)
        Catch
        End Try
    End Sub

    ' ---------------- Fullscreen ----------------

    Private Sub ToggleFullscreen()
        If _isFullscreen Then ExitFullscreen() Else EnterFullscreen()
    End Sub

    Private Sub EnterFullscreen()
        Me.WindowStyle = WindowStyle.None
        Me.WindowState = WindowState.Maximized
        Me.ResizeMode = ResizeMode.NoResize
        Me.Topmost = _settings.Topmost
        _isFullscreen = True
        btnFullscreenTop.Content = "⛶ Window"
        PokeControls()
    End Sub

    Private Sub ExitFullscreen()
        Me.Topmost = False
        Me.WindowStyle = WindowStyle.SingleBorderWindow
        Me.WindowState = WindowState.Normal
        Me.ResizeMode = ResizeMode.CanResize
        Me.Width = 1280
        Me.Height = 720
        _isFullscreen = False
        btnFullscreenTop.Content = "⛶ Fullscreen"
        PokeControls()
    End Sub

    ' ---------------- Buttons ----------------

    Private Async Sub BtnConnectWelcome_Click(sender As Object, e As RoutedEventArgs)
        Await ConnectHubAsync(txtHubWelcome.Text)
    End Sub

    Private Async Sub BtnConnectTop_Click(sender As Object, e As RoutedEventArgs)
        Await ConnectHubAsync(txtHubTop.Text)
    End Sub

    Private Async Sub TxtHub_KeyDown(sender As Object, e As KeyEventArgs)
        If e.Key = Key.Enter Then
            Dim box = TryCast(sender, TextBox)
            Await ConnectHubAsync(If(box Is Nothing, "", box.Text))
        End If
    End Sub

    Private Sub BtnDemoWelcome_Click(sender As Object, e As RoutedEventArgs)
        _settings.HubUrl = ""
        LocalStore.SaveSettings(_settings)
        txtHubWelcome.Text = ""
        txtHubTop.Text = ""
        _mode = "local"
        SetConn("demo", "Demo mode")
        ApplyBundle(Templates.DemoBundle(), "demo content", True)
    End Sub

    Private Sub BtnFullscreenWelcome_Click(sender As Object, e As RoutedEventArgs)
        If Not _isFullscreen Then EnterFullscreen()
    End Sub

    Private Sub BtnFullscreenTop_Click(sender As Object, e As RoutedEventArgs)
        ToggleFullscreen()
    End Sub

    Private Sub BtnSaveDeviceName_Click(sender As Object, e As RoutedEventArgs)
        Dim name = txtDeviceName.Text.Trim()
        If name = "" Then name = Environment.MachineName & " Display"
        _settings.DeviceName = name
        LocalStore.SaveSettings(_settings)
        txtDeviceName.Text = name
        txtWelcomeDevice.Text = "Device: " & name
        Toast("Display name saved: " & name, False)
    End Sub

    Private Async Sub BtnReload_Click(sender As Object, e As RoutedEventArgs)
        Await ReloadCurrentAsync()
    End Sub

    Private Sub ReloadCurrent()
        ReloadCurrentAsync()
    End Sub

    Private Async Function ReloadCurrentAsync() As Task
        If _mode = "hub" AndAlso _hub IsNot Nothing Then
            Try
                Dim bundle = Await _hub.GetPublishedAsync()
                If bundle IsNot Nothing AndAlso bundle.Layouts IsNot Nothing AndAlso bundle.Layouts.Count > 0 Then
                    ApplyBundle(bundle, "reload", True)
                    Return
                End If
            Catch ex As Exception
                Toast("Reload failed: " & ex.Message, True)
                Return
            End Try
        End If
        Dim sharedBundle = LocalStore.LoadSharedPublished()
        If sharedBundle IsNot Nothing AndAlso sharedBundle.Layouts IsNot Nothing AndAlso sharedBundle.Layouts.Count > 0 Then
            _lastLocalWrite = LocalStore.SharedPublishedLastWrite()
            ApplyBundle(sharedBundle, "reload", True)
            Return
        End If
        If _bundle IsNot Nothing Then
            PlayCurrent()
            Toast("Reloaded current playlist.", False)
        Else
            ShowWelcome(True)
        End If
    End Function

    Private Sub BtnExitApp_Click(sender As Object, e As RoutedEventArgs)
        Me.Close()
    End Sub

    Private Sub MainWindow_Closing(sender As Object, e As System.ComponentModel.CancelEventArgs)
        Try
            _playTimer.Stop()
            _hideTimer.Stop()
            _localTimer.Stop()
            _toastTimer.Stop()
            If _cts IsNot Nothing Then _cts.Cancel()
            If _renderer IsNot Nothing Then _renderer.Release()
            AllowScreenSleep()
        Catch
        End Try
    End Sub

End Class
