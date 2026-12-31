Imports System
Imports System.Collections.Generic
Imports System.IO

' ============================================================
'  LocalStore — files under %AppData%\CmsSignage\
'    settings.json        device id / name / hub IP (shared by both apps)
'    sender-draft.json    Sender layouts + media library
'    published.json       last bundle the Sender published (same-PC Receiver reads this)
'    receiver-cache.json  last bundle the Receiver played (offline playback)
'    media\               uploaded media files copied here by the Sender
' ============================================================
Public Module LocalStore

    Public ReadOnly Property Folder As String
        Get
            Dim folderPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "CmsSignage")
            Directory.CreateDirectory(folderPath)
            Return folderPath
        End Get
    End Property

    Public ReadOnly Property MediaFolder As String
        Get
            Dim mediaPath = Path.Combine(Folder, "media")
            Directory.CreateDirectory(mediaPath)
            Return mediaPath
        End Get
    End Property

    Public ReadOnly Property SettingsPath As String
        Get
            Return Path.Combine(Folder, "settings.json")
        End Get
    End Property

    Public ReadOnly Property DraftPath As String
        Get
            Return Path.Combine(Folder, "sender-draft.json")
        End Get
    End Property

    Public ReadOnly Property SharedPublishedPath As String
        Get
            Return Path.Combine(Folder, "published.json")
        End Get
    End Property

    Public ReadOnly Property ReceiverCachePath As String
        Get
            Return Path.Combine(Folder, "receiver-cache.json")
        End Get
    End Property

    Private Sub WriteJson(filePath As String, value As Object)
        Directory.CreateDirectory(Path.GetDirectoryName(filePath))
        File.WriteAllText(filePath, JsonUtil.SerializeObject(value))
    End Sub

    Private Function ReadJson(Of T)(filePath As String) As T
        Try
            If File.Exists(filePath) Then
                Return JsonUtil.Deserialize(Of T)(File.ReadAllText(filePath))
            End If
        Catch
            ' corrupt file -> treat as missing
        End Try
        Return Nothing
    End Function

    ' ---------- Device settings ----------

    Public Function EnsureSettings() As DeviceSettings
        Dim settings = ReadJson(Of DeviceSettings)(SettingsPath)
        If settings Is Nothing Then settings = New DeviceSettings()
        Dim changed As Boolean = False
        If String.IsNullOrWhiteSpace(settings.DeviceId) Then
            settings.DeviceId = "dev_" & Guid.NewGuid().ToString("N").Substring(0, 12)
            changed = True
        End If
        If String.IsNullOrWhiteSpace(settings.DeviceName) Then
            settings.DeviceName = Environment.MachineName & " Display"
            changed = True
        End If
        If changed Then SaveSettings(settings)
        Return settings
    End Function

    Public Sub SaveSettings(settings As DeviceSettings)
        If settings Is Nothing Then Return
        WriteJson(SettingsPath, settings)
    End Sub

    Public Function PairingCode(settings As DeviceSettings) As String
        Return PairingCodeFor(If(settings Is Nothing, "", settings.DeviceId))
    End Function

    Public Function PairingCodeFor(deviceId As String) As String
        Dim h As Long = 7
        If Not String.IsNullOrEmpty(deviceId) Then
            For Each ch In deviceId
                h = (h * 31 + AscW(ch)) Mod 100000000L
            Next
        End If
        Return (1000 + (h Mod 9000)).ToString("0000")
    End Function

    ' ---------- Sender draft ----------

    Public Function LoadDraft() As SenderDraft
        Return ReadJson(Of SenderDraft)(DraftPath)
    End Function

    Public Sub SaveDraft(draft As SenderDraft)
        If draft Is Nothing Then Return
        WriteJson(DraftPath, draft)
    End Sub

    ' ---------- Published bundle (same-PC sync + offline cache) ----------

    Public Sub SaveSharedPublished(bundle As Bundle)
        If bundle Is Nothing Then Return
        WriteJson(SharedPublishedPath, bundle)
    End Sub

    Public Function LoadSharedPublished() As Bundle
        Return ReadJson(Of Bundle)(SharedPublishedPath)
    End Function

    Public Function SharedPublishedLastWrite() As DateTime
        Try
            If File.Exists(SharedPublishedPath) Then Return File.GetLastWriteTimeUtc(SharedPublishedPath)
        Catch
        End Try
        Return DateTime.MinValue
    End Function

    Public Sub SaveReceiverCache(bundle As Bundle)
        If bundle Is Nothing Then Return
        WriteJson(ReceiverCachePath, bundle)
    End Sub

    Public Function LoadReceiverCache() As Bundle
        Return ReadJson(Of Bundle)(ReceiverCachePath)
    End Function

    ' ---------- Media files ----------

    Public Function MediaTypeFromExtension(extension As String) As String
        Select Case extension.ToLowerInvariant()
            Case ".mp4", ".mov", ".webm", ".wmv", ".avi", ".mkv"
                Return "video"
            Case ".mp3", ".wav", ".m4a", ".ogg", ".aac"
                Return "audio"
            Case ".jpg", ".jpeg", ".png", ".gif", ".webp", ".bmp"
                Return "image"
            Case Else
                Return "file"
        End Select
    End Function

    Public Function MimeFromExtension(extension As String) As String
        Select Case extension.ToLowerInvariant()
            Case ".jpg", ".jpeg"
                Return "image/jpeg"
            Case ".png"
                Return "image/png"
            Case ".gif"
                Return "image/gif"
            Case ".webp"
                Return "image/webp"
            Case ".bmp"
                Return "image/bmp"
            Case ".mp4"
                Return "video/mp4"
            Case ".webm"
                Return "video/webm"
            Case ".mov"
                Return "video/quicktime"
            Case ".mp3"
                Return "audio/mpeg"
            Case ".wav"
                Return "audio/wav"
            Case ".m4a"
                Return "audio/mp4"
            Case Else
                Return "application/octet-stream"
        End Select
    End Function

    Public Function ImportMediaFile(sourcePath As String) As MediaItem
        Dim ext = Path.GetExtension(sourcePath)
        Dim dest = Path.Combine(MediaFolder, Guid.NewGuid().ToString("N") & ext)
        File.Copy(sourcePath, dest, False)
        Dim info As New FileInfo(dest)
        Dim item As New MediaItem()
        item.Name = Path.GetFileName(sourcePath)
        item.Type = MediaTypeFromExtension(ext)
        item.LocalPath = dest
        item.Size = info.Length
        item.DataUrl = ""
        Return item
    End Function

    Public Function ToDataUrl(filePath As String) As String
        If String.IsNullOrEmpty(filePath) OrElse Not File.Exists(filePath) Then Return ""
        Dim mime = MimeFromExtension(Path.GetExtension(filePath))
        Dim bytes = File.ReadAllBytes(filePath)
        Return "data:" & mime & ";base64," & Convert.ToBase64String(bytes)
    End Function

    Public Function FormatBytes(size As Long) As String
        If size < 1024 Then Return size & " B"
        If size < 1024 * 1024 Then Return (size / 1024.0).ToString("0.0") & " KB"
        Return (size / 1048576.0).ToString("0.0") & " MB"
    End Function

End Module
