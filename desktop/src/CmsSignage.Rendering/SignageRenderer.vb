Imports System
Imports System.Collections.Generic
Imports System.IO
Imports System.Text.RegularExpressions
Imports System.Windows
Imports System.Windows.Controls
Imports System.Windows.Media
Imports System.Windows.Media.Imaging
Imports System.Windows.Threading
Imports CmsSignage.Core

' ============================================================
'  SignageRenderer — a Canvas (default 1920x1080 design size)
'  that draws one Layout exactly as the display will show it.
'  Host it inside a ViewBox with Stretch="Uniform" and it
'  scales cleanly to any screen / TV / portrait panel.
' ============================================================
Public Class SignageRenderer
    Inherits Canvas

    Private ReadOnly _clocks As New List(Of TextBlock)()
    Private ReadOnly _dates As New List(Of TextBlock)()
    Private ReadOnly _tickers As New List(Of TickerState)()
    Private ReadOnly _timer As New DispatcherTimer()
    Private _tickCount As Integer = 0

    Private Class TickerState
        Public Element As TextBlock
        Public X As Double
        Public Speed As Double
        Public ZoneWidth As Double
        Public TextWidth As Double
    End Class

    Public Sub New()
        Me.Width = 1920
        Me.Height = 1080
        Me.Background = Brushes.Black
        Me.ClipToBounds = True
        _timer.Interval = TimeSpan.FromMilliseconds(100)
        AddHandler _timer.Tick, AddressOf OnTimerTick
    End Sub

    Public Sub Release()
        _timer.Stop()
        _tickers.Clear()
        _clocks.Clear()
        _dates.Clear()
    End Sub

    Public Sub LoadLayout(layout As Layout, mediaMap As Dictionary(Of String, MediaItem))
        _timer.Stop()
        _tickers.Clear()
        _clocks.Clear()
        _dates.Clear()
        Children.Clear()
        _tickCount = 0

        If layout Is Nothing Then
            Background = Brushes.Black
            Return
        End If

        Dim designW As Double = If(layout.Width > 0, layout.Width, 1920)
        Dim designH As Double = If(layout.Height > 0, layout.Height, 1080)
        Me.Width = designW
        Me.Height = designH
        Background = ParseBackground(layout.Background)

        If layout.Zones IsNot Nothing Then
            For Each zone In layout.Zones
                If zone Is Nothing Then Continue For
                Try
                    RenderZone(zone, designW, designH, mediaMap)
                Catch
                    ' never let one bad zone blank the whole display
                End Try
            Next
        End If

        UpdateClockTexts()
        If _clocks.Count > 0 OrElse _dates.Count > 0 OrElse _tickers.Count > 0 Then
            _timer.Start()
        End If
    End Sub

    Private Sub OnTimerTick(sender As Object, e As EventArgs)
        If Me.Parent Is Nothing Then
            _timer.Stop()
            Return
        End If
        _tickCount += 1
        If _tickCount Mod 10 = 0 Then UpdateClockTexts()
        If _tickers.Count > 0 Then
            For Each t In _tickers
                t.X -= t.Speed * 0.1
                If t.X < -t.TextWidth Then t.X = t.ZoneWidth
                Dim transform = TryCast(t.Element.RenderTransform, TranslateTransform)
                If transform IsNot Nothing Then transform.X = t.X
            Next
        End If
    End Sub

    Private Sub UpdateClockTexts()
        Dim nowText = DateTime.Now.ToString("HH:mm")
        For Each tb In _clocks
            tb.Text = nowText
        Next
        Dim dateText = DateTime.Now.ToString("dddd, d MMMM yyyy")
        For Each tb In _dates
            tb.Text = dateText
        Next
    End Sub

    ' ---------------- Zone rendering ----------------

    Private Sub RenderZone(zone As Zone, designW As Double, designH As Double, mediaMap As Dictionary(Of String, MediaItem))
        Dim zoneW As Double = zone.W / 100.0 * designW
        Dim zoneH As Double = zone.H / 100.0 * designH

        Dim border As New Border()
        border.Width = Math.Max(1, zoneW)
        border.Height = Math.Max(1, zoneH)
        Canvas.SetLeft(border, zone.X / 100.0 * designW)
        Canvas.SetTop(border, zone.Y / 100.0 * designH)
        border.Background = ParseBrush(zone.Style.Bg)
        Dim radius As Double = zone.Style.BorderRadius
        If radius < 0 Then radius = 0
        Dim maxRadius As Double = Math.Min(zoneW, zoneH) / 2.0
        If radius > maxRadius Then radius = maxRadius
        border.CornerRadius = New CornerRadius(radius)
        Dim opacity As Double = zone.Style.Opacity
        If opacity < 0 Then opacity = 0
        If opacity > 1 Then opacity = 1
        border.Opacity = opacity
        border.ClipToBounds = True

        Dim media As MediaItem = FindMedia(zone, mediaMap)
        Select Case zone.Type.ToLowerInvariant()
            Case "image"
                border.Child = MakeImage(zone, media)
            Case "video"
                border.Child = MakeVideo(zone, media)
            Case "clock"
                Dim tb = MakeTextBlock(zone, "")
                tb.TextWrapping = TextWrapping.NoWrap
                _clocks.Add(tb)
                border.Child = tb
            Case "date"
                Dim tb = MakeTextBlock(zone, "")
                _dates.Add(tb)
                border.Child = tb
            Case "ticker"
                border.Child = MakeTicker(zone, zoneW)
            Case "url"
                border.Child = MakeUrlBlock(zone, media)
            Case Else
                ' text | shape | weather | anything else
                Dim text = zone.Content
                If String.IsNullOrEmpty(text) Then text = ""
                border.Child = MakeTextBlock(zone, text)
        End Select

        Children.Add(border)
    End Sub

    Private Function FindMedia(zone As Zone, mediaMap As Dictionary(Of String, MediaItem)) As MediaItem
        If mediaMap Is Nothing Then Return Nothing
        If String.IsNullOrEmpty(zone.MediaId) Then Return Nothing
        Dim media As MediaItem = Nothing
        If mediaMap.TryGetValue(zone.MediaId, media) Then Return media
        Return Nothing
    End Function

    Private Function MakeTextBlock(zone As Zone, text As String) As TextBlock
        Dim tb As New TextBlock()
        tb.Text = text
        tb.FontSize = If(zone.Style.FontSize > 0, zone.Style.FontSize, 28)
        tb.Foreground = ParseForeground(zone.Style.Color)
        tb.FontWeight = MapFontWeight(zone.Style.FontWeight)
        tb.TextAlignment = MapTextAlignment(zone.Style.Align)
        tb.TextWrapping = TextWrapping.Wrap
        tb.VerticalAlignment = VerticalAlignment.Center
        tb.Margin = New Thickness(8, 2, 8, 2)
        Return tb
    End Function

    Private Function MakeTicker(zone As Zone, zoneW As Double) As UIElement
        Dim grid As New Grid()
        grid.ClipToBounds = True
        Dim text = If(String.IsNullOrEmpty(zone.Content), "Ticker text…", zone.Content)
        Dim tb = MakeTextBlock(zone, text)
        tb.TextWrapping = TextWrapping.NoWrap
        tb.HorizontalAlignment = HorizontalAlignment.Left
        Dim fontSize As Double = If(zone.Style.FontSize > 0, zone.Style.FontSize, 24)
        Dim estWidth As Double = Math.Max(120, text.Length * fontSize * 0.62)
        Dim transform As New TranslateTransform()
        transform.X = zoneW
        tb.RenderTransform = transform
        Dim state As New TickerState()
        state.Element = tb
        state.X = zoneW
        state.ZoneWidth = zoneW
        state.TextWidth = estWidth
        state.Speed = Math.Max(70, fontSize * 4.5)
        _tickers.Add(state)
        grid.Children.Add(tb)
        Return grid
    End Function

    Private Function MakeUrlBlock(zone As Zone, media As MediaItem) As UIElement
        Dim url = zone.Content
        If String.IsNullOrEmpty(url) AndAlso media IsNot Nothing Then url = media.DataUrl
        Dim stack As New StackPanel()
        stack.VerticalAlignment = VerticalAlignment.Center
        stack.Margin = New Thickness(12)
        Dim title As New TextBlock()
        title.Text = "🌐  Web URL"
        title.FontSize = If(zone.Style.FontSize > 0, zone.Style.FontSize, 24)
        title.FontWeight = FontWeights.SemiBold
        title.Foreground = ParseForeground(zone.Style.Color)
        title.TextAlignment = MapTextAlignment(zone.Style.Align)
        Dim body As New TextBlock()
        body.Text = If(String.IsNullOrEmpty(url), "No URL set — add one in the Sender app.", url)
        body.FontSize = Math.Max(12, title.FontSize * 0.55)
        body.Foreground = ParseForeground(zone.Style.Color)
        body.TextWrapping = TextWrapping.Wrap
        body.TextAlignment = MapTextAlignment(zone.Style.Align)
        stack.Children.Add(title)
        stack.Children.Add(body)
        Return stack
    End Function

    Private Function MakeImage(zone As Zone, media As MediaItem) As UIElement
        Dim source = ResolveImageSource(zone, media)
        If String.IsNullOrEmpty(source) Then
            Return MakeTextBlock(zone, "🖼  No image assigned")
        End If
        Try
            Dim img As New Image()
            img.Stretch = MapStretch(zone.Style.ObjectFit)
            Dim bmp As New BitmapImage()
            bmp.BeginInit()
            bmp.CacheOption = BitmapCacheOption.OnLoad
            If source.StartsWith("data:", StringComparison.OrdinalIgnoreCase) Then
                Dim comma = source.IndexOf(",")
                If comma < 0 Then Return MakeTextBlock(zone, "🖼  Bad image data")
                Dim bytes = Convert.FromBase64String(source.Substring(comma + 1))
                bmp.StreamSource = New MemoryStream(bytes)
            ElseIf File.Exists(source) Then
                bmp.UriSource = New Uri(Path.GetFullPath(source), UriKind.Absolute)
            Else
                bmp.UriSource = New Uri(source, UriKind.Absolute)
            End If
            bmp.EndInit()
            img.Source = bmp
            Return img
        Catch
            Return MakeTextBlock(zone, "🖼  Image failed to load")
        End Try
    End Function

    Private Function MakeVideo(zone As Zone, media As MediaItem) As UIElement
        Dim source = ResolveVideoSource(zone, media)
        If String.IsNullOrEmpty(source) Then
            Return MakeTextBlock(zone, "🎬  No video assigned")
        End If
        Try
            Dim video As New MediaElement()
            video.LoadedBehavior = MediaState.Manual
            video.UnloadedBehavior = MediaState.Manual
            video.IsMuted = True
            video.Volume = 0
            video.ScrubbingEnabled = False
            video.Stretch = MapStretch(zone.Style.ObjectFit)
            If source.StartsWith("http", StringComparison.OrdinalIgnoreCase) Then
                video.Source = New Uri(source, UriKind.Absolute)
            Else
                video.Source = New Uri(Path.GetFullPath(source), UriKind.Absolute)
            End If
            AddHandler video.MediaOpened, Sub(s, e)
                                            Try
                                                video.Play()
                                            Catch
                                            End Try
                                        End Sub
            AddHandler video.MediaEnded, Sub(s, e)
                                             Try
                                                 video.Position = TimeSpan.Zero
                                                 video.Play()
                                             Catch
                                             End Try
                                         End Sub
            AddHandler video.Loaded, Sub(s, e)
                                         Try
                                             video.Play()
                                         Catch
                                         End Try
                                     End Sub
            Return video
        Catch
            Return MakeTextBlock(zone, "🎬  Video failed to load")
        End Try
    End Function

    Private Function ResolveImageSource(zone As Zone, media As MediaItem) As String
        If media IsNot Nothing Then
            If Not String.IsNullOrEmpty(media.LocalPath) AndAlso File.Exists(media.LocalPath) Then Return media.LocalPath
            If Not String.IsNullOrEmpty(media.DataUrl) Then Return media.DataUrl
        End If
        If Not String.IsNullOrEmpty(zone.Content) Then Return zone.Content
        Return ""
    End Function

    Private Function ResolveVideoSource(zone As Zone, media As MediaItem) As String
        If media IsNot Nothing Then
            If Not String.IsNullOrEmpty(media.LocalPath) AndAlso File.Exists(media.LocalPath) Then Return media.LocalPath
            If Not String.IsNullOrEmpty(media.DataUrl) Then
                If media.DataUrl.StartsWith("data:", StringComparison.OrdinalIgnoreCase) Then
                    Return DecodeVideoToTemp(media)
                End If
                Return media.DataUrl
            End If
        End If
        If Not String.IsNullOrEmpty(zone.Content) Then
            If File.Exists(zone.Content) OrElse zone.Content.StartsWith("http", StringComparison.OrdinalIgnoreCase) Then
                Return zone.Content
            End If
        End If
        Return ""
    End Function

    Private Function DecodeVideoToTemp(media As MediaItem) As String
        Try
            Dim dataUrl = media.DataUrl
            Dim comma = dataUrl.IndexOf(",")
            If comma < 0 Then Return ""
            Dim header = dataUrl.Substring(0, comma).ToLowerInvariant()
            Dim ext = ".mp4"
            If header.Contains("webm") Then ext = ".webm"
            If header.Contains("quicktime") Then ext = ".mov"
            Dim folder = Path.Combine(Path.GetTempPath(), "CmsSignage", "video")
            Directory.CreateDirectory(folder)
            Dim safeId = Regex.Replace(If(String.IsNullOrEmpty(media.Id), Guid.NewGuid().ToString("N"), media.Id), "[^A-Za-z0-9_-]", "")
            Dim tempPath = Path.Combine(folder, safeId & ext)
            If File.Exists(tempPath) Then
                Dim existing As New FileInfo(tempPath)
                If existing.Length > 0 Then Return tempPath
            End If
            File.WriteAllBytes(tempPath, Convert.FromBase64String(dataUrl.Substring(comma + 1)))
            Return tempPath
        Catch
            Return ""
        End Try
    End Function

    ' ---------------- Shared parsing helpers ----------------

    Public Shared Function MapFontWeight(weight As Double) As FontWeight
        If weight <= 400 Then Return FontWeights.Normal
        If weight <= 550 Then Return FontWeights.Medium
        If weight <= 650 Then Return FontWeights.SemiBold
        If weight <= 750 Then Return FontWeights.Bold
        If weight <= 850 Then Return FontWeights.ExtraBold
        Return FontWeights.Black
    End Function

    Public Shared Function MapTextAlignment(align As String) As TextAlignment
        Select Case If(String.IsNullOrEmpty(align), "", align.ToLowerInvariant())
            Case "center"
                Return TextAlignment.Center
            Case "right"
                Return TextAlignment.Right
            Case Else
                Return TextAlignment.Left
        End Select
    End Function

    Public Shared Function MapStretch(fit As String) As Stretch
        Select Case If(String.IsNullOrEmpty(fit), "", fit.ToLowerInvariant())
            Case "contain"
                Return Stretch.Uniform
            Case "fill"
                Return Stretch.Fill
            Case Else
                Return Stretch.UniformToFill
        End Select
    End Function

    Public Shared Function ParseForeground(value As String) As Brush
        Dim color As Color
        If TryParseColor(value, color) AndAlso color.A > 0 Then
            Return New SolidColorBrush(color)
        End If
        Return Brushes.White
    End Function

    Public Shared Function ParseBrush(value As String) As Brush
        Dim color As Color
        If TryParseColor(value, color) Then
            If color.A = 0 Then Return Brushes.Transparent
            Return New SolidColorBrush(color)
        End If
        Return Brushes.Transparent
    End Function

    Public Shared Function ParseBackground(background As LayoutBackground) As Brush
        If background Is Nothing Then Return Brushes.Black
        If String.Equals(background.Type, "gradient", StringComparison.OrdinalIgnoreCase) Then
            Dim colors As New List(Of Color)()
            Dim matches = Regex.Matches(If(background.Value, ""), "#[0-9A-Fa-f]{6}([0-9A-Fa-f]{2})?")
            For Each m As Match In matches
                Dim c As Color
                If TryParseColor(m.Value, c) Then colors.Add(c)
            Next
            If colors.Count >= 2 Then
                Dim gradient As New LinearGradientBrush()
                gradient.StartPoint = New Point(0, 0)
                gradient.EndPoint = New Point(1, 1)
                For i = 0 To colors.Count - 1
                    Dim pos As Double = i / CDbl(colors.Count - 1)
                    gradient.GradientStops.Add(New GradientStop(colors(i), pos))
                Next
                Return gradient
            End If
            If colors.Count = 1 Then Return New SolidColorBrush(colors(0))
            Return New SolidColorBrush(ParseHexOrDefault("#0F172A"))
        End If
        Dim parsed As Color
        If TryParseColor(background.Value, parsed) AndAlso parsed.A > 0 Then
            Return New SolidColorBrush(parsed)
        End If
        Return New SolidColorBrush(ParseHexOrDefault("#0F172A"))
    End Function

    Private Shared Function ParseHexOrDefault(value As String) As Color
        Dim c As Color
        If TryParseColor(value, c) Then Return c
        Return Colors.Black
    End Function

    Public Shared Function TryParseColor(value As String, ByRef resultColor As Color) As Boolean
        resultColor = Colors.Transparent
        If String.IsNullOrWhiteSpace(value) Then Return False
        Dim v = value.Trim()
        If String.Equals(v, "transparent", StringComparison.OrdinalIgnoreCase) Then
            resultColor = Colors.Transparent
            Return True
        End If
        If v.StartsWith("#") Then
            Try
                Dim hex = v.Substring(1)
                Select Case hex.Length
                    Case 3
                        resultColor = Color.FromRgb(HexByte(hex.Substring(0, 1) & hex.Substring(0, 1)),
                                              HexByte(hex.Substring(1, 1) & hex.Substring(1, 1)),
                                              HexByte(hex.Substring(2, 1) & hex.Substring(2, 1)))
                        Return True
                    Case 4
                        resultColor = Color.FromArgb(HexByte(hex.Substring(0, 1) & hex.Substring(0, 1)),
                                               HexByte(hex.Substring(1, 1) & hex.Substring(1, 1)),
                                               HexByte(hex.Substring(2, 1) & hex.Substring(2, 1)),
                                               HexByte(hex.Substring(3, 1) & hex.Substring(3, 1)))
                        Return True
                    Case 6
                        resultColor = Color.FromRgb(HexByte(hex.Substring(0, 2)), HexByte(hex.Substring(2, 2)), HexByte(hex.Substring(4, 2)))
                        Return True
                    Case 8
                        resultColor = Color.FromArgb(HexByte(hex.Substring(0, 2)), HexByte(hex.Substring(2, 2)), HexByte(hex.Substring(4, 2)), HexByte(hex.Substring(6, 2)))
                        Return True
                    Case Else
                        Return False
                End Select
            Catch
                Return False
            End Try
        End If
        If v.StartsWith("rgb", StringComparison.OrdinalIgnoreCase) Then
            Try
                Dim matches = Regex.Matches(v, "[\d.]+")
                If matches.Count >= 3 Then
                    Dim r = ClampByte(CDbl(matches(0).Value))
                    Dim g = ClampByte(CDbl(matches(1).Value))
                    Dim b = ClampByte(CDbl(matches(2).Value))
                    Dim a As Integer = 255
                    If v.StartsWith("rgba", StringComparison.OrdinalIgnoreCase) AndAlso matches.Count >= 4 Then
                        Dim alpha = CDbl(matches(3).Value)
                        If alpha <= 1 Then alpha = alpha * 255
                        a = ClampByte(alpha)
                    End If
                    resultColor = Color.FromArgb(CByte(a), CByte(r), CByte(g), CByte(b))
                    Return True
                End If
            Catch
                Return False
            End Try
            Return False
        End If
        Try
            Dim converted = ColorConverter.ConvertFromString(v)
            If converted IsNot Nothing Then
                resultColor = CType(converted, Color)
                Return True
            End If
        Catch
        End Try
        Return False
    End Function

    Private Shared Function HexByte(hex As String) As Byte
        Return CByte(Convert.ToInt32(hex, 16))
    End Function

    Private Shared Function ClampByte(value As Double) As Integer
        Dim i = CInt(Math.Round(value))
        If i < 0 Then Return 0
        If i > 255 Then Return 255
        Return i
    End Function

End Class
