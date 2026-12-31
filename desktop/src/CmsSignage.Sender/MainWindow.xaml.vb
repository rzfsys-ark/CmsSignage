Imports System
Imports System.Collections.Generic
Imports System.IO
Imports System.Linq
Imports System.Threading.Tasks
Imports System.Windows
Imports System.Windows.Controls
Imports System.Windows.Input
Imports System.Windows.Media
Imports System.Windows.Threading
Imports Microsoft.Win32
Imports CmsSignage.Core
Imports CmsSignage.Rendering

Partial Public Class MainWindow
    Inherits Window

    Private _settings As DeviceSettings
    Private _hub As HubClient
    Private _layouts As New List(Of Layout)()
    Private _media As New List(Of MediaItem)()
    Private _templates As New List(Of TemplateItem)()
    Private _selectedLayoutIndex As Integer = 0
    Private _selectedZoneId As String = ""
    Private _connected As Boolean = False
    Private _isFreshDraft As Boolean = False
    Private _syncing As Boolean = False

    Private _designCanvas As Canvas
    Private _canvasW As Double = 1920
    Private _canvasH As Double = 1080
    Private ReadOnly _zoneElements As New Dictionary(Of String, Border)()
    Private ReadOnly _zoneHandles As New Dictionary(Of String, Border)()

    Private _dragZone As Zone
    Private _dragBorder As Border
    Private _dragMode As String = ""
    Private _dragStart As Point
    Private _origX As Double
    Private _origY As Double
    Private _origW As Double
    Private _origH As Double

    Private _pollTimer As DispatcherTimer

    Private Shared ReadOnly AccentSolid As New SolidColorBrush(Color.FromRgb(14, 165, 233))
    Private Shared ReadOnly ZoneBorderIdle As New SolidColorBrush(Color.FromRgb(91, 125, 177))

    Public Sub New()
        InitializeComponent()
        Try
            Setup()
        Catch ex As Exception
            MessageBox.Show("CmsSignage Sender failed to start:" & vbCrLf & ex.Message, "CmsSignage", MessageBoxButton.OK, MessageBoxImage.Error)
        End Try
    End Sub

    Private Sub WireEvents()
        AddHandler btnNavLayouts.Click, AddressOf BtnNavLayouts_Click
        AddHandler btnNavMedia.Click, AddressOf BtnNavMedia_Click
        AddHandler btnNavTemplates.Click, AddressOf BtnNavTemplates_Click
        AddHandler btnNavReceivers.Click, AddressOf BtnNavReceivers_Click
        AddHandler btnConnect.Click, AddressOf BtnConnect_Click
        AddHandler btnPublish.Click, AddressOf BtnPublish_Click
        AddHandler btnRefreshReceivers.Click, AddressOf BtnRefreshReceivers_Click
        AddHandler btnPreview.Click, AddressOf BtnPreview_Click
        AddHandler lstLayouts.SelectionChanged, AddressOf LstLayouts_SelectionChanged
        AddHandler btnNewLayout.Click, AddressOf BtnNewLayout_Click
        AddHandler btnDuplicateLayout.Click, AddressOf BtnDuplicateLayout_Click
        AddHandler btnDeleteLayout.Click, AddressOf BtnDeleteLayout_Click
        AddHandler txtLayoutName.TextChanged, AddressOf TxtLayoutName_TextChanged
        AddHandler txtLayoutName.LostFocus, AddressOf TxtLayoutName_LostFocus
        AddHandler txtDuration.LostFocus, AddressOf TxtDuration_LostFocus
        AddHandler cmbCanvas.SelectionChanged, AddressOf CmbCanvas_SelectionChanged
        AddHandler txtLayoutBg.LostFocus, AddressOf TxtLayoutBg_LostFocus
        AddHandler sldX.ValueChanged, AddressOf PositionSliderChanged
        AddHandler sldY.ValueChanged, AddressOf PositionSliderChanged
        AddHandler sldW.ValueChanged, AddressOf PositionSliderChanged
        AddHandler sldH.ValueChanged, AddressOf PositionSliderChanged
        AddHandler sldFont.ValueChanged, AddressOf SldFont_ValueChanged
        AddHandler sldOpacity.ValueChanged, AddressOf SldOpacity_ValueChanged
        AddHandler sldRadius.ValueChanged, AddressOf SldRadius_ValueChanged
        AddHandler txtZoneContent.LostFocus, AddressOf TxtZoneContent_LostFocus
        AddHandler txtTextColor.LostFocus, AddressOf TxtTextColor_LostFocus
        AddHandler txtBgColor.LostFocus, AddressOf TxtBgColor_LostFocus
        AddHandler cmbAlign.SelectionChanged, AddressOf CmbAlign_SelectionChanged
        AddHandler cmbWeight.SelectionChanged, AddressOf CmbWeight_SelectionChanged
        AddHandler cmbFit.SelectionChanged, AddressOf CmbFit_SelectionChanged
        AddHandler cmbMedia.SelectionChanged, AddressOf CmbMedia_SelectionChanged
        AddHandler btnDuplicateZone.Click, AddressOf BtnDuplicateZone_Click
        AddHandler btnDeleteZone.Click, AddressOf BtnDeleteZone_Click
        AddHandler btnBringFront.Click, AddressOf BtnBringFront_Click
        AddHandler btnSendBack.Click, AddressOf BtnSendBack_Click
        AddHandler btnUploadMedia.Click, AddressOf BtnUploadMedia_Click
        AddHandler btnAssignMedia.Click, AddressOf BtnAssignMedia_Click
        AddHandler lstMedia.MouseDoubleClick, AddressOf LstMedia_MouseDoubleClick
        AddHandler btnDeleteMedia.Click, AddressOf BtnDeleteMedia_Click
        AddHandler btnApplyTemplate.Click, AddressOf BtnApplyTemplate_Click
        AddHandler Me.Closing, AddressOf MainWindow_Closing
    End Sub

    Private Sub Setup()
        WireEvents()
        _settings = LocalStore.EnsureSettings()
        txtHubIp.Text = _settings.HubUrl

        Dim draft = LocalStore.LoadDraft()
        If draft Is Nothing OrElse draft.Layouts Is Nothing OrElse draft.Layouts.Count = 0 Then
            _layouts = Templates.DemoBundle().Layouts
            _media = New List(Of MediaItem)()
            _selectedLayoutIndex = 0
            _isFreshDraft = True
        Else
            _layouts = draft.Layouts
            _media = If(draft.Media, New List(Of MediaItem)())
            _selectedLayoutIndex = Math.Min(Math.Max(0, draft.SelectedLayoutIndex), _layouts.Count - 1)
        End If
        FixLoadedModels()

        _templates = Templates.GetAll()
        FillTemplateList()
        RefreshLayoutList(_selectedLayoutIndexLong())
        RefreshMediaList()
        RefreshMediaCombo("")
        FillSwatches(pnlTextSwatches, "text", New String() {"#FFFFFF", "#0F172A", "#94A3B8", "#0EA5E9", "#22C55E", "#F59E0B", "#EF4444", "#8B5CF6", "#EC4899", "#334155", "#BAE6FD", "#FDE68A"})
        FillSwatches(pnlBgSwatches, "bg", New String() {"transparent", "#0F172A", "#FFFFFF", "#0EA5E9", "#0284C7", "#1E293B", "#F1F5F9", "#000000", "#7C3AED", "#DC2626", "#065F46", "#B45309"})
        FillSwatches(pnlLayoutBgSwatches, "layout", New String() {"#0F172A", "#FFFFFF", "#000000", "#0EA5E9", "#1E3A5F", "#F1F5F9", "#7C3AED", "#065F46"})

        WireWidgetButtons()
        SetNav("layouts")
        RefreshDesigner()
        UpdateProperties()

        _pollTimer = New DispatcherTimer()
        _pollTimer.Interval = TimeSpan.FromSeconds(10)
        AddHandler _pollTimer.Tick, AddressOf PollTick
        _pollTimer.Start()

        If Not String.IsNullOrWhiteSpace(_settings.HubUrl) Then
            AutoConnect()
        Else
            SetConnectionVisual(False, True)
            SetStatus("Demo / local mode: build a layout, then Publish. Enter the hub IP above to publish to network displays.")
        End If
    End Sub

    Private Function _selectedLayoutIndexLong() As Integer
        Return _selectedLayoutIndex
    End Function

    Private Async Sub AutoConnect()
        Await ConnectHubAsync()
    End Sub

    Private Async Sub PollTick(sender As Object, e As EventArgs)
        If _connected Then
            Try
                Await RefreshReceiversAsync()
            Catch
            End Try
        End If
    End Sub

    Private Sub FixLoadedModels()
        For Each lay In _layouts
            If lay.Background Is Nothing Then lay.Background = New LayoutBackground()
            If lay.Zones Is Nothing Then lay.Zones = New List(Of Zone)()
            For Each zone In lay.Zones
                If zone.Style Is Nothing Then zone.Style = New ZoneStyle()
                If zone.Content Is Nothing Then zone.Content = ""
                If zone.MediaId Is Nothing Then zone.MediaId = ""
                If String.IsNullOrEmpty(zone.Type) Then zone.Type = "text"
                If String.IsNullOrEmpty(zone.Id) Then zone.Id = ModelFactory.NewId()
            Next
        Next
        If _media Is Nothing Then _media = New List(Of MediaItem)()
    End Sub

    ' ---------------- Helpers ----------------

    Private Function CurrentLayout() As Layout
        If _layouts Is Nothing OrElse _layouts.Count = 0 Then Return Nothing
        If _selectedLayoutIndex < 0 Then _selectedLayoutIndex = 0
        If _selectedLayoutIndex >= _layouts.Count Then _selectedLayoutIndex = _layouts.Count - 1
        Return _layouts(_selectedLayoutIndex)
    End Function

    Private Function FindZone(id As String) As Zone
        Dim lay = CurrentLayout()
        If lay Is Nothing OrElse String.IsNullOrEmpty(id) Then Return Nothing
        For Each zone In lay.Zones
            If zone.Id = id Then Return zone
        Next
        Return Nothing
    End Function

    Private Function SelectedZone() As Zone
        Return FindZone(_selectedZoneId)
    End Function

    Private Function SelectedMedia() As MediaItem
        Dim idx = lstMedia.SelectedIndex
        If idx < 0 OrElse idx >= _media.Count Then Return Nothing
        Return _media(idx)
    End Function

    Private Sub SetStatus(message As String)
        txtStatus.Text = message
    End Sub

    Private Sub SaveDraft()
        Try
            Dim draft As New SenderDraft()
            draft.Layouts = _layouts
            draft.Media = _media
            draft.SelectedLayoutIndex = _selectedLayoutIndex
            LocalStore.SaveDraft(draft)
        Catch
        End Try
    End Sub

    Private Function Confirm(action As String) As Boolean
        Return MessageBox.Show(action & "?", "CmsSignage Sender", MessageBoxButton.YesNo, MessageBoxImage.Question) = MessageBoxResult.Yes
    End Function

    Private Sub SetConnectionVisual(connected As Boolean, demo As Boolean)
        If connected Then
            connDot.Fill = Brushes.LimeGreen
            txtConnStatus.Text = "Connected • " & If(_hub Is Nothing, "", _hub.BaseUrl)
        ElseIf demo Then
            connDot.Fill = Brushes.Orange
            txtConnStatus.Text = "Local / demo mode"
        Else
            connDot.Fill = Brushes.Gray
            txtConnStatus.Text = "Not connected"
        End If
    End Sub

    ' ---------------- Navigation ----------------

    Private Sub SetNav(panel As String)
        pnlLayouts.Visibility = If(panel = "layouts", Visibility.Visible, Visibility.Collapsed)
        pnlMedia.Visibility = If(panel = "media", Visibility.Visible, Visibility.Collapsed)
        pnlTemplates.Visibility = If(panel = "templates", Visibility.Visible, Visibility.Collapsed)
        pnlReceivers.Visibility = If(panel = "receivers", Visibility.Visible, Visibility.Collapsed)
        StyleNavButton(btnNavLayouts, panel = "layouts")
        StyleNavButton(btnNavMedia, panel = "media")
        StyleNavButton(btnNavTemplates, panel = "templates")
        StyleNavButton(btnNavReceivers, panel = "receivers")
    End Sub

    Private Sub StyleNavButton(button As Button, active As Boolean)
        If active Then
            Dim gradient = TryCast(TryFindResource("AccentGradient"), Brush)
            button.Background = If(gradient IsNot Nothing, gradient, Panel3Fallback())
            button.BorderBrush = AccentSolid
            button.FontWeight = FontWeights.SemiBold
            button.Foreground = Brushes.White
        Else
            button.Background = Panel3Fallback()
            button.BorderBrush = TryCast(TryFindResource("UiBorderBrush"), Brush)
            button.FontWeight = FontWeights.Normal
            button.Foreground = TryCast(TryFindResource("TextPrimaryBrush"), Brush)
        End If
    End Sub

    Private Function Panel3Fallback() As Brush
        Dim b = TryCast(TryFindResource("Panel3Brush"), Brush)
        If b IsNot Nothing Then Return b
        Return Brushes.SlateGray
    End Function

    Private Sub BtnNavLayouts_Click(sender As Object, e As RoutedEventArgs)
        SetNav("layouts")
    End Sub

    Private Sub BtnNavMedia_Click(sender As Object, e As RoutedEventArgs)
        SetNav("media")
    End Sub

    Private Sub BtnNavTemplates_Click(sender As Object, e As RoutedEventArgs)
        SetNav("templates")
    End Sub

    Private Async Sub BtnNavReceivers_Click(sender As Object, e As RoutedEventArgs)
        SetNav("receivers")
        Await RefreshReceiversAsync()
    End Sub

    ' ---------------- Hub connection / publish ----------------

    Private Async Sub BtnConnect_Click(sender As Object, e As RoutedEventArgs)
        Await ConnectHubAsync()
    End Sub

    Private Async Function ConnectHubAsync() As Task
        Dim url = HubClient.NormalizeUrl(txtHubIp.Text)
        If String.IsNullOrEmpty(url) Then
            _connected = False
            SetConnectionVisual(False, True)
            SetStatus("Enter the hub IP first, e.g. http://192.168.1.10:8080 (the IP of the PC running start-cmssignage.bat).")
            Return
        End If
        _settings.HubUrl = url
        LocalStore.SaveSettings(_settings)
        txtHubIp.Text = url
        If _hub Is Nothing Then _hub = New HubClient(url) Else _hub.BaseUrl = url
        SetStatus("Connecting to hub " & url & " …")
        txtConnStatus.Text = "Connecting…"
        Dim ok As Boolean = False
        Try
            ok = Await _hub.HealthAsync()
        Catch ex As Exception
            SetStatus("Could not reach hub: " & ex.Message)
        End Try
        If ok Then
            _connected = True
            SetConnectionVisual(True, False)
            SetStatus("Connected to hub at " & url)
            If _isFreshDraft Then
                Try
                    Dim serverLayouts = Await _hub.GetLayoutsAsync()
                    If serverLayouts IsNot Nothing AndAlso serverLayouts.Count > 0 Then
                        _layouts = serverLayouts
                        _selectedLayoutIndex = 0
                        _selectedZoneId = ""
                        FixLoadedModels()
                        RefreshLayoutList(0)
                        RefreshDesigner()
                        SaveDraft()
                        SetStatus("Imported " & serverLayouts.Count & " layout(s) from the hub.")
                    End If
                Catch
                End Try
            End If
            Await RefreshReceiversAsync()
        Else
            _connected = False
            SetConnectionVisual(False, True)
            SetStatus("Hub unreachable at " & url & " — working locally. Start the hub on that PC (start-cmssignage.bat) and check the IP / firewall.")
        End If
    End Function

    Private Async Sub BtnPublish_Click(sender As Object, e As RoutedEventArgs)
        Dim lay = CurrentLayout()
        If lay Is Nothing OrElse _layouts.Count = 0 Then
            SetStatus("Nothing to publish — create a layout first.")
            Return
        End If
        SaveDraft()
        Dim bundle = BuildBundle()
        Dim localOk As Boolean = False
        Try
            LocalStore.SaveSharedPublished(bundle)
            localOk = True
        Catch ex As Exception
            SetStatus("Local save failed: " & ex.Message)
            Return
        End Try
        txtLastPublished.Text = "Last published on this PC: " & DateTime.Now.ToString("HH:mm:ss")

        Dim url = HubClient.NormalizeUrl(txtHubIp.Text)
        If String.IsNullOrEmpty(url) Then
            SetStatus("Published locally. A Receiver on THIS PC updates instantly. Enter the hub IP above to publish to displays on other devices.")
            Return
        End If
        If _hub Is Nothing Then _hub = New HubClient(url) Else _hub.BaseUrl = url
        btnPublish.IsEnabled = False
        Try
            Await _hub.PublishAsync(bundle)
            _connected = True
            SetConnectionVisual(True, False)
            SetStatus("🚀 Published to the hub at " & url & " — receivers update live.")
            Await RefreshReceiversAsync()
        Catch ex As Exception
            SetStatus("Saved locally, but publishing to the hub failed: " & ex.Message & "  Check the hub IP and that the hub is running on that PC.")
        Finally
            btnPublish.IsEnabled = True
        End Try
    End Sub

    Private Function BuildBundle() As Bundle
        Dim draftBundle As New Bundle()
        draftBundle.Layouts = _layouts
        draftBundle.Media = _media
        Dim clonedBundle = JsonUtil.DeepClone(Of Bundle)(draftBundle)
        If clonedBundle.Layouts Is Nothing Then clonedBundle.Layouts = New List(Of Layout)()
        If clonedBundle.Media Is Nothing Then clonedBundle.Media = New List(Of MediaItem)()
        For Each m In clonedBundle.Media
            Try
                If Not String.IsNullOrEmpty(m.LocalPath) AndAlso File.Exists(m.LocalPath) Then
                    m.DataUrl = LocalStore.ToDataUrl(m.LocalPath)
                End If
            Catch
            End Try
        Next
        clonedBundle.PublishedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
        Return clonedBundle
    End Function

    Private Async Function RefreshReceiversAsync() As Task
        If _hub Is Nothing OrElse Not _connected Then
            lstReceivers.Items.Clear()
            lstReceivers.Items.Add("(not connected to a hub)")
            txtReceiversInfo.Text = "Connect to the hub by IP (top bar), then open the Receiver app on each display. Online receivers appear here automatically."
            Return
        End If
        Try
            Dim receivers = Await _hub.GetReceiversAsync()
            lstReceivers.Items.Clear()
            If receivers Is Nothing OrElse receivers.Count = 0 Then
                lstReceivers.Items.Add("(no receivers online yet)")
                txtReceiversInfo.Text = "No receivers online yet. Open CmsSignage Receiver on a display and connect it to " & _hub.BaseUrl & "."
            Else
                For Each r In receivers
                    lstReceivers.Items.Add(r.ToString())
                Next
                txtReceiversInfo.Text = receivers.Count & " receiver(s) online — Publish pushes to all of them instantly."
            End If
        Catch ex As Exception
            txtReceiversInfo.Text = "Could not load receivers: " & ex.Message
        End Try
    End Function

    Private Async Sub BtnRefreshReceivers_Click(sender As Object, e As RoutedEventArgs)
        Await RefreshReceiversAsync()
    End Sub

    Private Sub BtnPreview_Click(sender As Object, e As RoutedEventArgs)
        Dim lay = CurrentLayout()
        If lay Is Nothing Then
            SetStatus("Nothing to preview — create a layout first.")
            Return
        End If
        Dim renderer As New SignageRenderer()
        Dim tmpBundle As New Bundle()
        tmpBundle.Media = _media
        renderer.LoadLayout(lay, tmpBundle.MediaDictionary())
        Dim viewbox As New Viewbox()
        viewbox.Stretch = Stretch.Uniform
        viewbox.Child = renderer
        Dim win As New Window()
        win.Title = "Preview — " & lay.Name & "  (as the Receiver will show it)"
        win.WindowState = WindowState.Maximized
        win.Background = renderer.Background
        win.Content = viewbox
        AddHandler win.Closed, Sub(s2, e2) renderer.Release()
        win.ShowDialog()
    End Sub

    ' ---------------- Layouts list ----------------

    Private Sub RefreshLayoutList(selectIndex As Integer)
        lstLayouts.Items.Clear()
        For i = 0 To _layouts.Count - 1
            lstLayouts.Items.Add((i + 1).ToString() & ".  " & _layouts(i).Name)
        Next
        If _layouts.Count > 0 Then
            _selectedLayoutIndex = Math.Min(Math.Max(0, selectIndex), _layouts.Count - 1)
            lstLayouts.SelectedIndex = _selectedLayoutIndex
        End If
    End Sub

    Private Sub LstLayouts_SelectionChanged(sender As Object, e As SelectionChangedEventArgs)
        Dim idx = lstLayouts.SelectedIndex
        If idx < 0 OrElse idx >= _layouts.Count Then Return
        If idx = _selectedLayoutIndex AndAlso SelectedZone() IsNot Nothing Then Return
        _selectedLayoutIndex = idx
        _selectedZoneId = ""
        RefreshDesigner()
        UpdateProperties()
    End Sub

    Private Sub BtnNewLayout_Click(sender As Object, e As RoutedEventArgs)
        Dim lay = ModelFactory.NewLayout("Layout " & (_layouts.Count + 1).ToString())
        lay.Zones.Add(ModelFactory.NewZone("text"))
        _layouts.Add(lay)
        _selectedZoneId = ""
        RefreshLayoutList(_layouts.Count - 1)
        RefreshDesigner()
        SaveDraft()
        SetStatus("New layout created. It plays in the playlist in list order.")
    End Sub

    Private Sub BtnDuplicateLayout_Click(sender As Object, e As RoutedEventArgs)
        Dim lay = CurrentLayout()
        If lay Is Nothing Then Return
        Dim clone = JsonUtil.DeepClone(Of Layout)(lay)
        clone.Id = ModelFactory.NewId()
        clone.Name = lay.Name & " Copy"
        ModelFactory.FreshZoneIds(clone)
        _layouts.Insert(_selectedLayoutIndex + 1, clone)
        _selectedZoneId = ""
        RefreshLayoutList(_selectedLayoutIndex + 1)
        RefreshDesigner()
        SaveDraft()
        SetStatus("Layout duplicated.")
    End Sub

    Private Sub BtnDeleteLayout_Click(sender As Object, e As RoutedEventArgs)
        Dim lay = CurrentLayout()
        If lay Is Nothing Then Return
        If _layouts.Count <= 1 Then
            SetStatus("Keep at least one layout in the playlist.")
            Return
        End If
        If Not Confirm("Delete layout '" & lay.Name & "'") Then Return
        _layouts.RemoveAt(_selectedLayoutIndex)
        _selectedZoneId = ""
        RefreshLayoutList(Math.Min(_selectedLayoutIndex, _layouts.Count - 1))
        RefreshDesigner()
        SaveDraft()
        SetStatus("Layout deleted.")
    End Sub

    ' Layout toolbar (name / duration / canvas / background, bound in RefreshDesigner)

    Private Sub TxtLayoutName_TextChanged(sender As Object, e As TextChangedEventArgs)
        Dim lay = CurrentLayout()
        If lay Is Nothing Then Return
        lay.Name = txtLayoutName.Text
        SaveDraft()
    End Sub

    Private Sub TxtLayoutName_LostFocus(sender As Object, e As RoutedEventArgs)
        RefreshLayoutList(_selectedLayoutIndex)
    End Sub

    Private Sub TxtDuration_LostFocus(sender As Object, e As RoutedEventArgs)
        Dim lay = CurrentLayout()
        If lay Is Nothing Then Return
        Dim value As Double
        If Double.TryParse(txtDuration.Text, value) Then
            lay.Duration = Math.Max(1, Math.Min(3600, value))
        End If
        txtDuration.Text = lay.Duration.ToString("0")
        SaveDraft()
    End Sub

    Private Sub CmbCanvas_SelectionChanged(sender As Object, e As SelectionChangedEventArgs)
        If _syncing Then Return
        Dim lay = CurrentLayout()
        If lay Is Nothing Then Return
        Dim item = TryCast(cmbCanvas.SelectedItem, ComboBoxItem)
        If item Is Nothing OrElse item.Tag Is Nothing Then Return
        Dim parts = item.Tag.ToString().Split("x"c)
        If parts.Length <> 2 Then Return
        Dim w As Double, h As Double
        If Double.TryParse(parts(0), w) AndAlso Double.TryParse(parts(1), h) Then
            lay.Width = w
            lay.Height = h
            RefreshDesigner()
            SaveDraft()
        End If
    End Sub

    Private Sub TxtLayoutBg_LostFocus(sender As Object, e As RoutedEventArgs)
        ApplyLayoutBackground(txtLayoutBg.Text)
    End Sub

    Private Sub ApplyLayoutBackground(value As String)
        Dim lay = CurrentLayout()
        If lay Is Nothing Then Return
        Dim v = If(value, "").Trim()
        If String.IsNullOrEmpty(v) Then Return
        If v.StartsWith("linear-gradient", StringComparison.OrdinalIgnoreCase) Then
            lay.Background.Type = "gradient"
            lay.Background.Value = v
        Else
            Dim c As Color
            If Not SignageRenderer.TryParseColor(v, c) Then
                SetStatus("That background color was not recognised. Use hex like #0F172A.")
                txtLayoutBg.Text = lay.Background.Value
                Return
            End If
            lay.Background.Type = "color"
            lay.Background.Value = v
        End If
        RefreshDesigner()
        SaveDraft()
    End Sub

    Private Sub SyncLayoutToolbar(lay As Layout)
        _syncing = True
        Try
            txtLayoutName.Text = lay.Name
            txtDuration.Text = lay.Duration.ToString("0")
            txtLayoutBg.Text = lay.Background.Value
            Dim key = CInt(lay.Width).ToString() & "x" & CInt(lay.Height).ToString()
            For i = 0 To cmbCanvas.Items.Count - 1
                Dim item = TryCast(cmbCanvas.Items(i), ComboBoxItem)
                If item IsNot Nothing AndAlso item.Tag IsNot Nothing AndAlso item.Tag.ToString() = key Then
                    cmbCanvas.SelectedIndex = i
                    Exit For
                End If
            Next
        Finally
            _syncing = False
        End Try
    End Sub

    ' ---------------- Widgets ----------------

    Private Sub WireWidgetButtons()
        Dim buttons = New Button() {btnAddText, btnAddImage, btnAddVideo, btnAddClock, btnAddDate, btnAddTicker, btnAddUrl, btnAddShape, btnAddWeather}
        For Each b In buttons
            AddHandler b.Click, AddressOf WidgetButtonClicked
        Next
    End Sub

    Private Function WidgetTypeForButton(sender As Object) As String
        If sender Is btnAddText Then Return "text"
        If sender Is btnAddImage Then Return "image"
        If sender Is btnAddVideo Then Return "video"
        If sender Is btnAddClock Then Return "clock"
        If sender Is btnAddDate Then Return "date"
        If sender Is btnAddTicker Then Return "ticker"
        If sender Is btnAddUrl Then Return "url"
        If sender Is btnAddShape Then Return "shape"
        If sender Is btnAddWeather Then Return "weather"
        Return "text"
    End Function

    Private Sub WidgetButtonClicked(sender As Object, e As RoutedEventArgs)
        AddZone(WidgetTypeForButton(sender))
    End Sub

    Private Sub AddZone(type As String)
        Dim lay = CurrentLayout()
        If lay Is Nothing Then Return
        Dim zone = ModelFactory.NewZone(type)
        If type <> "ticker" Then
            Dim offset = (lay.Zones.Count Mod 4) * 4
            zone.X = Math.Min(90, zone.X + offset)
            zone.Y = Math.Min(85, zone.Y + offset)
        End If
        If (type = "image" OrElse type = "video") Then
            Dim media = SelectedMedia()
            If media IsNot Nothing AndAlso media.Type = type Then zone.MediaId = media.Id
        End If
        lay.Zones.Add(zone)
        _selectedZoneId = zone.Id
        RefreshDesigner()
        SaveDraft()
        SetStatus("Added " & type & " zone — drag it on the canvas, edit it on the right.")
    End Sub

    ' ---------------- Designer canvas ----------------

    Private Sub RefreshDesigner()
        Dim lay = CurrentLayout()
        If lay Is Nothing Then Return
        _canvasW = If(lay.Width > 0, lay.Width, 1920)
        _canvasH = If(lay.Height > 0, lay.Height, 1080)

        _designCanvas = New Canvas()
        _designCanvas.Width = _canvasW
        _designCanvas.Height = _canvasH
        _designCanvas.Background = SignageRenderer.ParseBackground(lay.Background)
        _designCanvas.ClipToBounds = True
        designerViewbox.Child = _designCanvas
        AddHandler _designCanvas.MouseMove, AddressOf DesignCanvas_MouseMove
        AddHandler _designCanvas.MouseLeftButtonUp, AddressOf DesignCanvas_MouseUp

        DrawGridLines()
        _zoneElements.Clear()
        _zoneHandles.Clear()
        For Each zone In lay.Zones
            CreateZoneElement(zone)
        Next

        If lay.Zones.Count = 0 Then
            Dim hint As New TextBlock()
            hint.Text = "This layout is empty — add a widget from the left panel."
            hint.FontSize = 42
            hint.FontWeight = FontWeights.SemiBold
            hint.Foreground = Brushes.SlateGray
            Canvas.SetLeft(hint, _canvasW * 0.22)
            Canvas.SetTop(hint, _canvasH * 0.45)
            _designCanvas.Children.Add(hint)
        End If

        SyncLayoutToolbar(lay)
        If SelectedZone() Is Nothing Then _selectedZoneId = ""
        UpdateProperties()
    End Sub

    Private Sub DrawGridLines()
        Dim brush As New SolidColorBrush(Color.FromArgb(45, 120, 160, 220))
        For i = 1 To 9
            Dim xLine As New System.Windows.Shapes.Line()
            xLine.X1 = _canvasW * i / 10.0 : xLine.X2 = _canvasW * i / 10.0
            xLine.Y1 = 0 : xLine.Y2 = _canvasH
            xLine.Stroke = brush
            xLine.StrokeThickness = 1
            xLine.IsHitTestVisible = False
            _designCanvas.Children.Add(xLine)
            Dim yLine As New System.Windows.Shapes.Line()
            yLine.Y1 = _canvasH * i / 10.0 : yLine.Y2 = _canvasH * i / 10.0
            yLine.X1 = 0 : yLine.X2 = _canvasW
            yLine.Stroke = brush
            yLine.StrokeThickness = 1
            yLine.IsHitTestVisible = False
            _designCanvas.Children.Add(yLine)
        Next
    End Sub

    Private Function DesignerFontSize(zone As Zone) As Double
        Dim zoneHpx = zone.H / 100.0 * _canvasH
        Dim size = zone.Style.FontSize * (_canvasH / 1080.0)
        If size < 14 Then size = 14
        If zoneHpx > 30 AndAlso size > zoneHpx * 0.75 Then size = zoneHpx * 0.75
        Return size
    End Function

    Private Function ZoneLabel(zone As Zone) As String
        Dim icon = "T"
        Select Case zone.Type.ToLowerInvariant()
            Case "image"
                icon = "▣"
            Case "video"
                icon = "▶"
            Case "clock"
                icon = "◷"
            Case "date"
                icon = "▦"
            Case "ticker"
                icon = "➤"
            Case "url"
                icon = "🌐"
            Case "shape"
                icon = "★"
            Case "weather"
                icon = "☀"
        End Select
        Dim detail = If(zone.Content, "").Replace(vbCrLf, " ").Trim()
        If zone.Type = "clock" Then detail = "Live clock"
        If zone.Type = "date" Then detail = "Live date"
        If zone.Type = "image" OrElse zone.Type = "video" Then
            detail = ""
            For Each m In _media
                If m.Id = zone.MediaId Then detail = m.Name
            Next
            If detail = "" AndAlso Not String.IsNullOrEmpty(zone.Content) Then detail = Path.GetFileName(zone.Content)
            If detail = "" Then detail = "no media assigned"
        End If
        If detail.Length > 70 Then detail = detail.Substring(0, 70) & "…"
        Return icon & "   " & detail
    End Function

    Private Sub CreateZoneElement(zone As Zone)
        Dim isSelected = (zone.Id = _selectedZoneId)
        Dim border As New Border()
        border.Tag = zone.Id
        border.Width = Math.Max(10, zone.W / 100.0 * _canvasW)
        border.Height = Math.Max(10, zone.H / 100.0 * _canvasH)
        Canvas.SetLeft(border, zone.X / 100.0 * _canvasW)
        Canvas.SetTop(border, zone.Y / 100.0 * _canvasH)

        Dim bgBrush = SignageRenderer.ParseBrush(zone.Style.Bg)
        If bgBrush Is Brushes.Transparent Then
            bgBrush = New SolidColorBrush(Color.FromArgb(150, 30, 41, 59))
        End If
        border.Background = bgBrush
        border.BorderBrush = If(isSelected, AccentSolid, ZoneBorderIdle)
        border.BorderThickness = New Thickness(If(isSelected, 3, 1))
        Dim radius = Math.Max(0, zone.Style.BorderRadius)
        border.CornerRadius = New CornerRadius(radius)
        border.Opacity = Math.Max(0.35, Math.Min(1, zone.Style.Opacity))
        border.Cursor = Cursors.SizeAll

        Dim grid As New Grid()
        Dim label As New TextBlock()
        label.Text = ZoneLabel(zone)
        label.Margin = New Thickness(10, 4, 10, 4)
        label.TextWrapping = TextWrapping.Wrap
        label.Foreground = SignageRenderer.ParseForeground(zone.Style.Color)
        label.FontWeight = FontWeights.SemiBold
        label.FontSize = DesignerFontSize(zone)
        label.VerticalAlignment = VerticalAlignment.Center
        grid.Children.Add(label)

        Dim handle As New Border()
        handle.Tag = zone.Id
        handle.Width = 20
        handle.Height = 20
        handle.Background = AccentSolid
        handle.CornerRadius = New CornerRadius(5)
        handle.HorizontalAlignment = HorizontalAlignment.Right
        handle.VerticalAlignment = VerticalAlignment.Bottom
        handle.Margin = New Thickness(4)
        handle.Cursor = Cursors.SizeNWSE
        handle.Visibility = If(isSelected, Visibility.Visible, Visibility.Collapsed)
        Dim handleText As New TextBlock()
        handleText.Text = "⤡"
        handleText.Foreground = Brushes.White
        handleText.FontSize = 13
        handleText.HorizontalAlignment = HorizontalAlignment.Center
        handleText.VerticalAlignment = VerticalAlignment.Center
        handle.Child = handleText
        grid.Children.Add(handle)

        border.Child = grid
        _zoneElements(zone.Id) = border
        _zoneHandles(zone.Id) = handle
        _designCanvas.Children.Add(border)
        AddHandler border.MouseLeftButtonDown, AddressOf ZoneBorder_MouseDown
        AddHandler handle.MouseLeftButtonDown, AddressOf ZoneHandle_MouseDown
    End Sub

    Private Sub ZoneBorder_MouseDown(sender As Object, e As MouseButtonEventArgs)
        Dim zoneBorder = TryCast(sender, Border)
        If zoneBorder Is Nothing Then Return
        Dim zone = FindZone(CStr(zoneBorder.Tag))
        If zone Is Nothing Then Return
        SelectZone(zone.Id)
        StartDrag(zone, zoneBorder, "move")
        e.Handled = True
    End Sub

    Private Sub ZoneHandle_MouseDown(sender As Object, e As MouseButtonEventArgs)
        Dim handle = TryCast(sender, Border)
        If handle Is Nothing Then Return
        Dim zone = FindZone(CStr(handle.Tag))
        If zone Is Nothing Then Return
        SelectZone(zone.Id)
        Dim parentBorder As Border = Nothing
        If _zoneElements.TryGetValue(zone.Id, parentBorder) Then
            StartDrag(zone, parentBorder, "resize")
        End If
        e.Handled = True
    End Sub

    Private Sub StartDrag(zone As Zone, border As Border, mode As String)
        _dragZone = zone
        _dragBorder = border
        _dragMode = mode
        _dragStart = Mouse.GetPosition(_designCanvas)
        _origX = zone.X : _origY = zone.Y : _origW = zone.W : _origH = zone.H
        border.CaptureMouse()
    End Sub

    Private Sub DesignCanvas_MouseMove(sender As Object, e As MouseEventArgs)
        If _dragZone Is Nothing OrElse _designCanvas Is Nothing Then Return
        If _canvasW <= 0 OrElse _canvasH <= 0 Then Return
        Dim pos = Mouse.GetPosition(_designCanvas)
        Dim dxPct = (pos.X - _dragStart.X) / _canvasW * 100.0
        Dim dyPct = (pos.Y - _dragStart.Y) / _canvasH * 100.0
        Dim snapEnabled = (Keyboard.Modifiers <> ModifierKeys.Alt)
        If _dragMode = "resize" Then
            _dragZone.W = Snap(ClampValue(_origW + dxPct, 3, 100 - _dragZone.X), snapEnabled)
            _dragZone.H = Snap(ClampValue(_origH + dyPct, 3, 100 - _dragZone.Y), snapEnabled)
        Else
            _dragZone.X = Snap(ClampValue(_origX + dxPct, 0, Math.Max(0, 100 - _dragZone.W)), snapEnabled)
            _dragZone.Y = Snap(ClampValue(_origY + dyPct, 0, Math.Max(0, 100 - _dragZone.H)), snapEnabled)
        End If
        MoveZoneElement(_dragZone)
        _syncing = True
        Try
            SetPositionControls(_dragZone)
        Finally
            _syncing = False
        End Try
    End Sub

    Private Sub DesignCanvas_MouseUp(sender As Object, e As MouseButtonEventArgs)
        If _dragZone Is Nothing Then Return
        If _dragBorder IsNot Nothing Then _dragBorder.ReleaseMouseCapture()
        _dragZone = Nothing
        _dragBorder = Nothing
        _dragMode = ""
        SaveDraft()
        RefreshDesigner()
    End Sub

    Private Function ClampValue(value As Double, min As Double, max As Double) As Double
        If max < min Then max = min
        If value < min Then Return min
        If value > max Then Return max
        Return value
    End Function

    Private Function Snap(value As Double, enabled As Boolean) As Double
        If enabled Then Return Math.Round(value * 2) / 2.0
        Return value
    End Function

    Private Sub MoveZoneElement(zone As Zone)
        Dim border As Border = Nothing
        If Not _zoneElements.TryGetValue(zone.Id, border) Then Return
        Canvas.SetLeft(border, zone.X / 100.0 * _canvasW)
        Canvas.SetTop(border, zone.Y / 100.0 * _canvasH)
        border.Width = Math.Max(10, zone.W / 100.0 * _canvasW)
        border.Height = Math.Max(10, zone.H / 100.0 * _canvasH)
    End Sub

    Private Sub SelectZone(id As String)
        _selectedZoneId = If(id, "")
        For Each kv In _zoneElements
            Dim selected = (kv.Key = _selectedZoneId)
            kv.Value.BorderBrush = If(selected, AccentSolid, ZoneBorderIdle)
            kv.Value.BorderThickness = New Thickness(If(selected, 3, 1))
            Dim handle As Border = Nothing
            If _zoneHandles.TryGetValue(kv.Key, handle) Then
                handle.Visibility = If(selected, Visibility.Visible, Visibility.Collapsed)
            End If
        Next
        UpdateProperties()
    End Sub

    ' ---------------- Properties panel ----------------

    Private Sub SetPositionControls(zone As Zone)
        sldX.Value = zone.X : sldY.Value = zone.Y
        sldW.Value = zone.W : sldH.Value = zone.H
        lblXVal.Text = zone.X.ToString("0.#") & "%"
        lblYVal.Text = zone.Y.ToString("0.#") & "%"
        lblWVal.Text = zone.W.ToString("0.#") & "%"
        lblHVal.Text = zone.H.ToString("0.#") & "%"
    End Sub

    Private Sub UpdateProperties()
        Dim zone = SelectedZone()
        _syncing = True
        Try
            Dim editable = New Control() {txtZoneContent, cmbMedia, sldX, sldY, sldW, sldH, sldFont, txtTextColor, txtBgColor, cmbAlign, cmbWeight, cmbFit, sldOpacity, sldRadius, btnDuplicateZone, btnDeleteZone, btnBringFront, btnSendBack}
            For Each c In editable
                c.IsEnabled = (zone IsNot Nothing)
            Next
            If zone Is Nothing Then
                lblSelectedZone.Text = "No zone selected"
                lblZoneType.Text = "Click a zone on the canvas, or add a widget from the left panel."
                txtZoneContent.Text = ""
                txtTextColor.Text = ""
                txtBgColor.Text = ""
                lblXVal.Text = "" : lblYVal.Text = "" : lblWVal.Text = "" : lblHVal.Text = ""
                lblFontVal.Text = "" : lblOpacityVal.Text = "" : lblRadiusVal.Text = ""
                Return
            End If
            lblSelectedZone.Text = ZoneLabel(zone)
            lblZoneType.Text = "Type: " & zone.Type & "   •   drag to move, blue corner to resize"
            txtZoneContent.Text = zone.Content
            RefreshMediaCombo(zone.MediaId)
            SetPositionControls(zone)
            sldFont.Value = ClampValue(zone.Style.FontSize, sldFont.Minimum, sldFont.Maximum)
            lblFontVal.Text = CInt(zone.Style.FontSize).ToString()
            txtTextColor.Text = zone.Style.Color
            txtBgColor.Text = zone.Style.Bg
            SetComboText(cmbAlign, zone.Style.Align)
            SetComboText(cmbWeight, WeightText(zone.Style.FontWeight))
            SetComboText(cmbFit, zone.Style.ObjectFit)
            sldOpacity.Value = ClampValue(zone.Style.Opacity, sldOpacity.Minimum, sldOpacity.Maximum)
            lblOpacityVal.Text = zone.Style.Opacity.ToString("0.00")
            sldRadius.Value = ClampValue(zone.Style.BorderRadius, sldRadius.Minimum, sldRadius.Maximum)
            lblRadiusVal.Text = CInt(zone.Style.BorderRadius).ToString()
        Finally
            _syncing = False
        End Try
    End Sub

    Private Sub SetComboText(combo As ComboBox, text As String)
        For i = 0 To combo.Items.Count - 1
            Dim item = TryCast(combo.Items(i), ComboBoxItem)
            If item IsNot Nothing AndAlso String.Equals(item.Content.ToString(), text, StringComparison.OrdinalIgnoreCase) Then
                combo.SelectedIndex = i
                Return
            End If
        Next
        combo.SelectedIndex = -1
    End Sub

    Private Function GetComboText(combo As ComboBox) As String
        Dim item = TryCast(combo.SelectedItem, ComboBoxItem)
        If item Is Nothing Then Return ""
        Return item.Content.ToString()
    End Function

    Private Function WeightText(weight As Double) As String
        If weight <= 400 Then Return "Normal"
        If weight <= 550 Then Return "Medium"
        If weight <= 650 Then Return "SemiBold"
        If weight <= 750 Then Return "Bold"
        If weight <= 850 Then Return "ExtraBold"
        Return "ExtraBold"
    End Function

    Private Function WeightValue(text As String) As Double
        Select Case text.ToLowerInvariant()
            Case "medium"
                Return 500
            Case "semibold"
                Return 600
            Case "bold"
                Return 700
            Case "extrabold"
                Return 800
            Case Else
                Return 400
        End Select
    End Function

    Private Sub PositionSliderChanged(sender As Object, e As RoutedPropertyChangedEventArgs(Of Double))
        If _syncing Then Return
        Dim zone = SelectedZone()
        If zone Is Nothing Then Return
        _syncing = True
        Try
            zone.X = sldX.Value : zone.Y = sldY.Value
            zone.W = sldW.Value : zone.H = sldH.Value
            SetPositionControls(zone)
        Finally
            _syncing = False
        End Try
        MoveZoneElement(zone)
    End Sub

    Private Sub SldFont_ValueChanged(sender As Object, e As RoutedPropertyChangedEventArgs(Of Double))
        If _syncing Then Return
        Dim zone = SelectedZone()
        If zone Is Nothing Then Return
        zone.Style.FontSize = sldFont.Value
        lblFontVal.Text = CInt(sldFont.Value).ToString()
        UpdateZoneVisual(zone)
        SaveDraft()
    End Sub

    Private Sub SldOpacity_ValueChanged(sender As Object, e As RoutedPropertyChangedEventArgs(Of Double))
        If _syncing Then Return
        Dim zone = SelectedZone()
        If zone Is Nothing Then Return
        zone.Style.Opacity = sldOpacity.Value
        lblOpacityVal.Text = sldOpacity.Value.ToString("0.00")
        UpdateZoneVisual(zone)
        SaveDraft()
    End Sub

    Private Sub SldRadius_ValueChanged(sender As Object, e As RoutedPropertyChangedEventArgs(Of Double))
        If _syncing Then Return
        Dim zone = SelectedZone()
        If zone Is Nothing Then Return
        zone.Style.BorderRadius = sldRadius.Value
        lblRadiusVal.Text = CInt(sldRadius.Value).ToString()
        UpdateZoneVisual(zone)
        SaveDraft()
    End Sub

    Private Sub UpdateZoneVisual(zone As Zone)
        Dim border As Border = Nothing
        If Not _zoneElements.TryGetValue(zone.Id, border) Then Return
        Dim bgBrush = SignageRenderer.ParseBrush(zone.Style.Bg)
        If bgBrush Is Brushes.Transparent Then bgBrush = New SolidColorBrush(Color.FromArgb(150, 30, 41, 59))
        border.Background = bgBrush
        border.Opacity = Math.Max(0.35, Math.Min(1, zone.Style.Opacity))
        border.CornerRadius = New CornerRadius(Math.Max(0, zone.Style.BorderRadius))
        Dim zoneGrid = TryCast(border.Child, Grid)
        If zoneGrid IsNot Nothing AndAlso zoneGrid.Children.Count > 0 Then
            Dim label = TryCast(zoneGrid.Children(0), TextBlock)
            If label IsNot Nothing Then
                label.Text = ZoneLabel(zone)
                label.FontSize = DesignerFontSize(zone)
                label.Foreground = SignageRenderer.ParseForeground(zone.Style.Color)
            End If
        End If
    End Sub

    Private Sub TxtZoneContent_LostFocus(sender As Object, e As RoutedEventArgs)
        Dim zone = SelectedZone()
        If zone Is Nothing Then Return
        zone.Content = txtZoneContent.Text
        RefreshDesigner()
        SaveDraft()
    End Sub

    Private Sub TxtTextColor_LostFocus(sender As Object, e As RoutedEventArgs)
        ApplyZoneColor("text", txtTextColor.Text)
    End Sub

    Private Sub TxtBgColor_LostFocus(sender As Object, e As RoutedEventArgs)
        ApplyZoneColor("bg", txtBgColor.Text)
    End Sub

    Private Sub ApplyZoneColor(kind As String, value As String)
        Dim zone = SelectedZone()
        If zone Is Nothing Then Return
        Dim v = If(value, "").Trim()
        If v = "" Then Return
        Dim c As Color
        Dim isTransparent = String.Equals(v, "transparent", StringComparison.OrdinalIgnoreCase)
        If Not isTransparent AndAlso Not SignageRenderer.TryParseColor(v, c) Then
            SetStatus("Color '" & v & "' was not recognised. Use hex like #0EA5E9.")
            UpdateProperties()
            Return
        End If
        If kind = "text" Then
            If isTransparent Then
                SetStatus("Text color cannot be transparent.")
                UpdateProperties()
                Return
            End If
            zone.Style.Color = v
            txtTextColor.Text = v
        Else
            zone.Style.Bg = v
            txtBgColor.Text = v
        End If
        RefreshDesigner()
        SaveDraft()
    End Sub

    Private Sub CmbAlign_SelectionChanged(sender As Object, e As SelectionChangedEventArgs)
        If _syncing Then Return
        Dim zone = SelectedZone()
        If zone Is Nothing Then Return
        zone.Style.Align = GetComboText(cmbAlign).ToLowerInvariant()
        RefreshDesigner()
        SaveDraft()
    End Sub

    Private Sub CmbWeight_SelectionChanged(sender As Object, e As SelectionChangedEventArgs)
        If _syncing Then Return
        Dim zone = SelectedZone()
        If zone Is Nothing Then Return
        zone.Style.FontWeight = WeightValue(GetComboText(cmbWeight))
        RefreshDesigner()
        SaveDraft()
    End Sub

    Private Sub CmbFit_SelectionChanged(sender As Object, e As SelectionChangedEventArgs)
        If _syncing Then Return
        Dim zone = SelectedZone()
        If zone Is Nothing Then Return
        zone.Style.ObjectFit = GetComboText(cmbFit).ToLowerInvariant()
        SaveDraft()
    End Sub

    Private Sub CmbMedia_SelectionChanged(sender As Object, e As SelectionChangedEventArgs)
        If _syncing Then Return
        Dim zone = SelectedZone()
        If zone Is Nothing Then Return
        Dim choice = TryCast(cmbMedia.SelectedItem, MediaChoice)
        Dim mediaId = If(choice Is Nothing, "", choice.Id)
        zone.MediaId = mediaId
        If Not String.IsNullOrEmpty(mediaId) Then
            For Each m In _media
                If m.Id = mediaId AndAlso (m.Type = "image" OrElse m.Type = "video") Then
                    zone.Type = m.Type
                End If
            Next
        End If
        RefreshDesigner()
        SaveDraft()
    End Sub

    Private Sub BtnDuplicateZone_Click(sender As Object, e As RoutedEventArgs)
        Dim lay = CurrentLayout()
        Dim zone = SelectedZone()
        If lay Is Nothing OrElse zone Is Nothing Then Return
        Dim clone = JsonUtil.DeepClone(Of Zone)(zone)
        clone.Id = ModelFactory.NewId()
        clone.X = Math.Min(95, clone.X + 3)
        clone.Y = Math.Min(95, clone.Y + 3)
        Dim idx = lay.Zones.IndexOf(zone)
        lay.Zones.Insert(idx + 1, clone)
        _selectedZoneId = clone.Id
        RefreshDesigner()
        SaveDraft()
    End Sub

    Private Sub BtnDeleteZone_Click(sender As Object, e As RoutedEventArgs)
        Dim lay = CurrentLayout()
        Dim zone = SelectedZone()
        If lay Is Nothing OrElse zone Is Nothing Then Return
        lay.Zones.Remove(zone)
        _selectedZoneId = ""
        RefreshDesigner()
        SaveDraft()
        SetStatus("Zone deleted.")
    End Sub

    Private Sub BtnBringFront_Click(sender As Object, e As RoutedEventArgs)
        MoveZoneLayer(1)
    End Sub

    Private Sub BtnSendBack_Click(sender As Object, e As RoutedEventArgs)
        MoveZoneLayer(-1)
    End Sub

    Private Sub MoveZoneLayer(direction As Integer)
        Dim lay = CurrentLayout()
        Dim zone = SelectedZone()
        If lay Is Nothing OrElse zone Is Nothing Then Return
        Dim idx = lay.Zones.IndexOf(zone)
        Dim target = idx + direction
        If target < 0 OrElse target >= lay.Zones.Count Then Return
        lay.Zones.RemoveAt(idx)
        lay.Zones.Insert(target, zone)
        RefreshDesigner()
        SaveDraft()
    End Sub

    ' ---------------- Color swatches ----------------

    Private Sub FillSwatches(panel As WrapPanel, kind As String, palette As String())
        panel.Children.Clear()
        For Each colorHex In palette
            Dim btn As New Button()
            btn.Width = 24
            btn.Height = 24
            btn.Margin = New Thickness(2)
            btn.Padding = New Thickness(0)
            btn.ToolTip = colorHex
            btn.Tag = kind & "|" & colorHex
            If colorHex = "transparent" Then
                btn.Background = New SolidColorBrush(Color.FromRgb(30, 41, 59))
                btn.Content = "∅"
                btn.Foreground = Brushes.White
                btn.FontSize = 11
            Else
                btn.Background = SignageRenderer.ParseBrush(colorHex)
            End If
            AddHandler btn.Click, AddressOf SwatchClicked
            panel.Children.Add(btn)
        Next
    End Sub

    Private Sub SwatchClicked(sender As Object, e As RoutedEventArgs)
        Dim btn = TryCast(sender, Button)
        If btn Is Nothing OrElse btn.Tag Is Nothing Then Return
        Dim parts = btn.Tag.ToString().Split("|"c)
        If parts.Length <> 2 Then Return
        If parts(0) = "text" Then
            ApplyZoneColor("text", parts(1))
        ElseIf parts(0) = "bg" Then
            ApplyZoneColor("bg", parts(1))
        ElseIf parts(0) = "layout" Then
            txtLayoutBg.Text = parts(1)
            ApplyLayoutBackground(parts(1))
        End If
    End Sub

    ' ---------------- Media library ----------------

    Private Sub RefreshMediaList()
        lstMedia.Items.Clear()
        For Each m In _media
            Dim icon = "📄"
            If m.Type = "image" Then icon = "🖼"
            If m.Type = "video" Then icon = "▶"
            If m.Type = "audio" Then icon = "🎵"
            lstMedia.Items.Add(icon & "  " & m.Name & "   (" & m.Type & ", " & LocalStore.FormatBytes(m.Size) & ")")
        Next
    End Sub

    Private Sub RefreshMediaCombo(selectId As String)
        Dim wasSyncing = _syncing
        _syncing = True
        Try
            cmbMedia.Items.Clear()
            cmbMedia.Items.Add(New MediaChoice With {.Id = "", .Label = "— No media —"})
            For Each m In _media
                cmbMedia.Items.Add(New MediaChoice With {.Id = m.Id, .Label = m.Name & " (" & m.Type & ")"})
            Next
            Dim found As Boolean = False
            For i = 0 To cmbMedia.Items.Count - 1
                Dim choice = TryCast(cmbMedia.Items(i), MediaChoice)
                If choice IsNot Nothing AndAlso choice.Id = If(selectId, "") Then
                    cmbMedia.SelectedIndex = i
                    found = True
                    Exit For
                End If
            Next
            If Not found Then cmbMedia.SelectedIndex = 0
        Finally
            _syncing = wasSyncing
        End Try
    End Sub

    Private Sub BtnUploadMedia_Click(sender As Object, e As RoutedEventArgs)
        Dim dlg As New OpenFileDialog()
        dlg.Title = "Upload media to CmsSignage"
        dlg.Filter = "Images & videos|*.jpg;*.jpeg;*.png;*.gif;*.webp;*.bmp;*.mp4;*.mov;*.webm;*.wmv|All files|*.*"
        dlg.Multiselect = True
        If dlg.ShowDialog() = True Then
            Dim added = 0
            For Each filePath In dlg.FileNames
                Try
                    _media.Add(LocalStore.ImportMediaFile(filePath))
                    added += 1
                Catch ex As Exception
                    SetStatus("Could not import '" & Path.GetFileName(filePath) & "': " & ex.Message)
                End Try
            Next
            RefreshMediaList()
            RefreshMediaCombo("")
            SaveDraft()
            If added > 0 Then SetStatus("Imported " & added & " media file(s). Double-click one to place it on the canvas.")
        End If
    End Sub

    Private Sub AssignMediaToSelectedZone(media As MediaItem)
        Dim zone = SelectedZone()
        If zone Is Nothing Then
            zone = ModelFactory.NewZone(If(media.Type = "video", "video", "image"))
            zone.X = 15 : zone.Y = 15 : zone.W = 70 : zone.H = 65
            CurrentLayout().Zones.Add(zone)
            _selectedZoneId = zone.Id
        End If
        zone.MediaId = media.Id
        If media.Type = "image" OrElse media.Type = "video" Then zone.Type = media.Type
        RefreshDesigner()
        SaveDraft()
        SetStatus("Assigned '" & media.Name & "' to the selected zone. Press Publish to send it to the displays.")
    End Sub

    Private Sub BtnAssignMedia_Click(sender As Object, e As RoutedEventArgs)
        Dim media = SelectedMedia()
        If media Is Nothing Then
            SetStatus("Select a media item first.")
            Return
        End If
        AssignMediaToSelectedZone(media)
    End Sub

    Private Sub LstMedia_MouseDoubleClick(sender As Object, e As MouseButtonEventArgs)
        Dim media = SelectedMedia()
        If media Is Nothing Then Return
        AssignMediaToSelectedZone(media)
    End Sub

    Private Sub BtnDeleteMedia_Click(sender As Object, e As RoutedEventArgs)
        Dim media = SelectedMedia()
        If media Is Nothing Then Return
        If Not Confirm("Delete media '" & media.Name & "' from the library") Then Return
        _media.Remove(media)
        For Each lay In _layouts
            For Each zone In lay.Zones
                If zone.MediaId = media.Id Then zone.MediaId = ""
            Next
        Next
        RefreshMediaList()
        RefreshMediaCombo("")
        RefreshDesigner()
        SaveDraft()
        SetStatus("Media deleted.")
    End Sub

    ' ---------------- Templates ----------------

    Private Sub FillTemplateList()
        lstTemplates.Items.Clear()
        For Each t In _templates
            lstTemplates.Items.Add(t)
        Next
        If _templates.Count > 0 Then lstTemplates.SelectedIndex = 0
    End Sub

    Private Sub BtnApplyTemplate_Click(sender As Object, e As RoutedEventArgs)
        Dim lay = CurrentLayout()
        Dim template = TryCast(lstTemplates.SelectedItem, TemplateItem)
        If lay Is Nothing OrElse template Is Nothing Then Return
        If lay.Zones.Count > 0 AndAlso Not Confirm("Replace the zones of '" & lay.Name & "' with template '" & template.Name & "'") Then Return
        Dim cloned = JsonUtil.DeepClone(Of List(Of Zone))(template.Zones)
        lay.Zones = cloned
        For Each z In lay.Zones
            z.Id = ModelFactory.NewId()
        Next
        _selectedZoneId = If(lay.Zones.Count > 0, lay.Zones(0).Id, "")
        RefreshDesigner()
        SaveDraft()
        SetStatus("Template '" & template.Name & "' applied. Now assign media and Publish.")
    End Sub

    ' ---------------- Window ----------------

    Private Sub MainWindow_Closing(sender As Object, e As System.ComponentModel.CancelEventArgs)
        SaveDraft()
        If _pollTimer IsNot Nothing Then _pollTimer.Stop()
    End Sub

End Class

Public Class MediaChoice
    Public Property Id As String = ""
    Public Property Label As String = ""

    Public Overrides Function ToString() As String
        Return Label
    End Function
End Class
