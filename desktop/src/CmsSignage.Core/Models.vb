Imports System
Imports System.Collections.Generic
Imports System.Linq

' ============================================================
'  CmsSignage.Core — data models (VB.NET)
'  These mirror the JSON used by the hub server (server.js)
'  and the web apps, so desktop / web / Android all speak
'  the same format over the LAN IP connection.
' ============================================================

Public Class LayoutBackground
    Public Property Type As String = "color"
    Public Property Value As String = "#0F172A"
End Class

Public Class ZoneStyle
    Public Property FontSize As Double = 28
    Public Property Color As String = "#FFFFFF"
    Public Property Bg As String = "transparent"
    Public Property Align As String = "left"
    Public Property FontWeight As Double = 600
    Public Property Opacity As Double = 1
    Public Property BorderRadius As Double = 8
    Public Property ObjectFit As String = "cover"
End Class

Public Class Zone
    Public Property Id As String = Guid.NewGuid().ToString("N")
    ' text | image | video | clock | date | ticker | url | shape | weather
    Public Property Type As String = "text"
    Public Property X As Double = 5
    Public Property Y As Double = 5
    Public Property W As Double = 30
    Public Property H As Double = 20
    Public Property Content As String = ""
    Public Property MediaId As String = ""
    Public Property Style As ZoneStyle = New ZoneStyle()
End Class

Public Class MediaItem
    Public Property Id As String = Guid.NewGuid().ToString("N")
    Public Property Name As String = ""
    ' image | video | audio | file
    Public Property Type As String = "image"
    Public Property DataUrl As String = ""
    ' Desktop-only: local file path on the Sender PC (copied into AppData\CmsSignage\media).
    ' Harmless extra field when published — web receivers simply ignore it.
    Public Property LocalPath As String = ""
    Public Property Size As Long = 0

    Public Overrides Function ToString() As String
        Return Name
    End Function
End Class

Public Class Layout
    Public Property Id As String = Guid.NewGuid().ToString("N")
    Public Property Name As String = "Untitled Layout"
    Public Property Width As Double = 1920
    Public Property Height As Double = 1080
    Public Property Background As LayoutBackground = New LayoutBackground()
    Public Property Duration As Double = 10
    Public Property Zones As List(Of Zone) = New List(Of Zone)()
    Public Property UpdatedAt As Long? = Nothing
End Class

Public Class Bundle
    Public Property Layouts As List(Of Layout) = New List(Of Layout)()
    Public Property Media As List(Of MediaItem) = New List(Of MediaItem)()
    Public Property PublishedAt As Long? = Nothing
    Public Property Version As Integer = 1

    Public Function MediaDictionary() As Dictionary(Of String, MediaItem)
        Dim map As New Dictionary(Of String, MediaItem)()
        If Media IsNot Nothing Then
            For Each m In Media
                If m IsNot Nothing AndAlso Not String.IsNullOrEmpty(m.Id) Then map(m.Id) = m
            Next
        End If
        Return map
    End Function
End Class

Public Class ReceiverInfo
    Public Property Id As String = ""
    Public Property Name As String = ""
    Public Property Code As String = ""
    Public Property Ua As String = ""
    Public Property At As Long? = Nothing
    Public Property Ip As String = ""

    Public Overrides Function ToString() As String
        Dim extra As String = If(String.IsNullOrEmpty(Code), "", " • PIN " & Code)
        Return Name & extra & If(String.IsNullOrEmpty(Ip), "", " • " & Ip)
    End Function
End Class

Public Class DeviceSettings
    Public Property DeviceId As String = ""
    Public Property DeviceName As String = ""
    Public Property HubUrl As String = ""
    Public Property Topmost As Boolean = False
End Class

Public Class SenderDraft
    Public Property Layouts As List(Of Layout) = New List(Of Layout)()
    Public Property Media As List(Of MediaItem) = New List(Of MediaItem)()
    Public Property SelectedLayoutIndex As Integer = 0
End Class

Public Module ModelFactory

    Public Function NewId() As String
        Return Guid.NewGuid().ToString("N")
    End Function

    Public Function NewLayout(name As String) As Layout
        Dim layout As New Layout()
        layout.Name = If(String.IsNullOrWhiteSpace(name), "Untitled Layout", name)
        layout.UpdatedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
        Return layout
    End Function

    Public Function NewZone(type As String) As Zone
        Dim zone As New Zone()
        zone.Type = If(String.IsNullOrWhiteSpace(type), "text", type.ToLowerInvariant())
        Select Case zone.Type
            Case "text"
                zone.Content = "Double-click to edit text"
                zone.W = 40 : zone.H = 18
                zone.Style.FontSize = 44
                zone.Style.FontWeight = 700
            Case "image"
                zone.Content = ""
                zone.W = 60 : zone.H = 50
                zone.Style.Bg = "#1E293B"
                zone.Style.BorderRadius = 12
            Case "video"
                zone.Content = ""
                zone.W = 70 : zone.H = 55
                zone.Style.Bg = "#000000"
                zone.Style.ObjectFit = "contain"
            Case "clock"
                zone.Content = ""
                zone.W = 36 : zone.H = 16
                zone.Style.FontSize = 72
                zone.Style.Align = "center"
                zone.Style.FontWeight = 800
                zone.Style.Bg = "rgba(255,255,255,0.08)"
                zone.Style.BorderRadius = 16
            Case "date"
                zone.Content = ""
                zone.W = 40 : zone.H = 10
                zone.Style.FontSize = 32
                zone.Style.Align = "center"
                zone.Style.FontWeight = 700
            Case "ticker"
                zone.Content = "CmsSignage  •  Type your scrolling news here  •  "
                zone.X = 0 : zone.Y = 92 : zone.W = 100 : zone.H = 8
                zone.Style.FontSize = 24
                zone.Style.Bg = "#0284C7"
                zone.Style.BorderRadius = 0
            Case "url"
                zone.Content = "https://example.com"
                zone.W = 60 : zone.H = 45
                zone.Style.FontSize = 24
                zone.Style.Bg = "transparent"
            Case "shape"
                zone.Content = "★"
                zone.W = 24 : zone.H = 24
                zone.Style.FontSize = 64
                zone.Style.Align = "center"
                zone.Style.Bg = "#0EA5E9"
                zone.Style.BorderRadius = 16
            Case "weather"
                zone.Content = "☀ 28°C Sunny"
                zone.W = 36 : zone.H = 14
                zone.Style.FontSize = 40
                zone.Style.FontWeight = 700
            Case Else
                zone.Content = "Text"
        End Select
        Return zone
    End Function

    Public Function FreshZoneIds(layout As Layout) As Layout
        If layout Is Nothing Then Return layout
        If layout.Zones IsNot Nothing Then
            For Each z In layout.Zones
                z.Id = NewId()
            Next
        End If
        Return layout
    End Function

End Module
