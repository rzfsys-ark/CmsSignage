Imports System
Imports System.Collections.Generic
Imports System.IO
Imports System.Net.Http
Imports System.Text
Imports System.Text.Json
Imports System.Threading
Imports System.Threading.Tasks

' ============================================================
'  HubClient — talks to the CmsSignage hub server by IP.
'  Endpoints (server/server.js):
'    GET  /api/health      POST /api/publish     GET  /api/published
'    POST /api/heartbeat   GET  /api/receivers   GET  /api/layouts
'    GET  /api/events      (Server-Sent Events, live push)
' ============================================================
Public Class HubClient

    Private ReadOnly _http As HttpClient
    Private ReadOnly _streamHttp As HttpClient
    Private _baseUrl As String = ""

    Public Sub New(baseUrl As String)
        _http = New HttpClient()
        _http.Timeout = TimeSpan.FromSeconds(30)
        _streamHttp = New HttpClient()
        _streamHttp.Timeout = Timeout.InfiniteTimeSpan
        Me.BaseUrl = baseUrl
    End Sub

    Public Property BaseUrl As String
        Get
            Return _baseUrl
        End Get
        Set(value As String)
            _baseUrl = NormalizeUrl(value)
        End Set
    End Property

    Public Shared Function NormalizeUrl(raw As String) As String
        If String.IsNullOrWhiteSpace(raw) Then Return ""
        Dim u As String = raw.Trim().TrimEnd("/"c)
        If Not u.StartsWith("http://", StringComparison.OrdinalIgnoreCase) AndAlso
           Not u.StartsWith("https://", StringComparison.OrdinalIgnoreCase) Then
            u = "http://" & u
        End If
        Return u
    End Function

    Private Sub EnsureBase()
        If String.IsNullOrWhiteSpace(_baseUrl) Then
            Throw New InvalidOperationException("No hub IP set. Enter the PC IP address, e.g. http://192.168.1.10:8080")
        End If
    End Sub

    Private Async Function GetStringAsync(apiPath As String) As Task(Of String)
        EnsureBase()
        Using response = Await _http.GetAsync(_baseUrl & apiPath)
            Dim body = Await response.Content.ReadAsStringAsync()
            If Not response.IsSuccessStatusCode Then
                Throw New HttpRequestException("Hub returned " & CInt(response.StatusCode) & ": " & body)
            End If
            Return body
        End Using
    End Function

    Private Async Function PostJsonAsync(apiPath As String, payload As Object) As Task(Of String)
        EnsureBase()
        Dim json = JsonUtil.SerializeObject(payload)
        Using content As New StringContent(json, Encoding.UTF8, "application/json")
            Using response = Await _http.PostAsync(_baseUrl & apiPath, content)
                Dim body = Await response.Content.ReadAsStringAsync()
                If Not response.IsSuccessStatusCode Then
                    Throw New HttpRequestException("Hub returned " & CInt(response.StatusCode) & ": " & body)
                End If
                Return body
            End Using
        End Using
    End Function

    Public Async Function HealthAsync() As Task(Of Boolean)
        Try
            Dim body = Await GetStringAsync("/api/health")
            Using doc = JsonDocument.Parse(body)
                Dim okElement As JsonElement
                If doc.RootElement.TryGetProperty("ok", okElement) Then
                    Return okElement.ValueKind = JsonValueKind.True
                End If
            End Using
            Return True
        Catch
            Return False
        End Try
    End Function

    Public Async Function GetPublishedAsync() As Task(Of Bundle)
        Dim body = Await GetStringAsync("/api/published")
        Return JsonUtil.Deserialize(Of Bundle)(body)
    End Function

    Public Async Function PublishAsync(bundle As Bundle) As Task
        Await PostJsonAsync("/api/publish", bundle)
    End Function

    Public Async Function GetLayoutsAsync() As Task(Of List(Of Layout))
        Dim body = Await GetStringAsync("/api/layouts")
        Dim wrapper = JsonUtil.Deserialize(Of LayoutsResponse)(body)
        If wrapper Is Nothing OrElse wrapper.Layouts Is Nothing Then Return New List(Of Layout)()
        Return wrapper.Layouts
    End Function

    Public Async Function HeartbeatAsync(info As ReceiverInfo) As Task
        Await PostJsonAsync("/api/heartbeat", info)
    End Function

    Public Async Function GetReceiversAsync() As Task(Of List(Of ReceiverInfo))
        Dim body = Await GetStringAsync("/api/receivers")
        Dim wrapper = JsonUtil.Deserialize(Of ReceiversResponse)(body)
        If wrapper Is Nothing OrElse wrapper.Receivers Is Nothing Then Return New List(Of ReceiverInfo)()
        Return wrapper.Receivers
    End Function

    ''' <summary>
    ''' Opens the SSE stream. The callback receives each "data:" payload (JSON text)
    ''' on a background thread — marshal to the UI thread in the caller.
    ''' Returns when the stream ends or the token is cancelled.
    ''' </summary>
    Public Async Function SubscribeEventsAsync(token As CancellationToken, onEvent As Action(Of String)) As Task
        EnsureBase()
        Using request As New HttpRequestMessage(HttpMethod.Get, _baseUrl & "/api/events")
            request.Headers.Accept.ParseAdd("text/event-stream")
            Using response = Await _streamHttp.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token)
                response.EnsureSuccessStatusCode()
                Using stream = Await response.Content.ReadAsStreamAsync()
                    Using reader As New StreamReader(stream)
                        While Not token.IsCancellationRequested
                            Dim line = Await reader.ReadLineAsync()
                            If line Is Nothing Then Exit While
                            Dim trimmed = line.Trim()
                            If trimmed.StartsWith("data:") Then
                                Dim payload = trimmed.Substring(5).Trim()
                                If Not String.IsNullOrEmpty(payload) AndAlso onEvent IsNot Nothing Then
                                    onEvent(payload)
                                End If
                            End If
                        End While
                    End Using
                End Using
            End Using
        End Using
    End Function

    Public Class LayoutsResponse
        Public Property Layouts As List(Of Layout)
    End Class

    Public Class ReceiversResponse
        Public Property Receivers As List(Of ReceiverInfo)
    End Class

End Class
