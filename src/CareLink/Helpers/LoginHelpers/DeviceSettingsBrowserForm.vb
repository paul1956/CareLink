' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.IO
Imports System.Runtime.InteropServices
Imports Microsoft.Web.WebView2.Core
Imports Microsoft.Web.WebView2.WinForms

Friend Class DeviceSettingsBrowserForm
    Inherits Form

    Private Const SelectionScript As String =
        "(() => {" &
        " const target = document.querySelector('#reportDeviceSettings');" &
        " const button = document.querySelector('#p-button-generate-reports');" &
        " const reports = Array.from(document.querySelectorAll('ul.report-definition'));" &
        " if (!target || !button || reports.length < 2 || !reports.includes(target)) return 'waiting';" &
        " const boxes = reports.map(r => r.querySelector('input[type=checkbox]'));" &
        " if (boxes.some(b => !b) || boxes.some((b, i) => b.disabled && b.checked !== (reports[i] === target)))" &
        "   return 'invalid';" &
        " let changed = false;" &
        " boxes.forEach((b, i) => { if (b.checked !== (reports[i] === target)) { b.click(); changed = true; } });" &
        " if (changed) return 'selecting';" &
        " if (boxes.filter(b => b.checked).length !== 1 || !boxes[reports.indexOf(target)].checked)" &
        "   return 'invalid';" &
        " if (button.disabled || button.getAttribute('aria-disabled') === 'true') return 'waiting';" &
        " button.click(); return 'started';" &
        "})()"

    Private ReadOnly _browser As New WebView2 With {
        .Dock = DockStyle.Fill,
        .CreationProperties = New CoreWebView2CreationProperties With {.IsInPrivateModeEnabled = True}}
    Private ReadOnly _status As New Label With {.Dock = DockStyle.Top, .Height = 25}
    Private ReadOnly _site As New Label With {.Dock = DockStyle.Top, .Height = 20}
    Private ReadOnly _timer As New System.Windows.Forms.Timer With {.Interval = 750}
    Private ReadOnly _baseUri As Uri
    Private ReadOnly _destination As String
    Private ReadOnly _userName As String
    Private _busy As Boolean
    Private _confirmed As Boolean
    Private _generationStarted As Boolean
    Private _reportStarted As DateTime
    Private _selectionAttempts As Integer
    Private _download As CoreWebView2DownloadOperation
    Private _downloadPath As String
    Private _downloadedReport As PdfSettingsRecord
    Private _closing As Boolean

    Friend Sub New(serverRegion As ServerLocation, userName As String, destination As String)
        Dim host As String
        Select Case serverRegion
            Case ServerLocation.US
                host = "carelink.minimed.com"
            Case ServerLocation.EU
                host = "carelink.minimed.eu"
            Case ServerLocation.CLINICAL
                host = "carelink-trials.minimed.com"
            Case Else
                Throw New ArgumentOutOfRangeException(paramName:=NameOf(serverRegion))
        End Select

        _baseUri = New Uri($"https://{host}/")
        _userName = userName
        _destination = destination
        Me.Text = "Refresh Device Settings Report"
        Me.Width = Math.Min(1200, Screen.PrimaryScreen.WorkingArea.Width - 100)
        Me.Height = Math.Min(900, Screen.PrimaryScreen.WorkingArea.Height - 100)
        _status.Text = "Sign in to CareLink Personal if necessary. Close this window to cancel."
        _site.Text = $"Selected site: {_baseUri.Host}"
        Me.Controls.Add(_browser)
        Me.Controls.Add(_status)
        Me.Controls.Add(_site)
        AddHandler Me.Load, AddressOf Me.InitializeBrowser
        AddHandler Me.FormClosing, AddressOf Me.OnFormClosing
        AddHandler Me.FormClosed, Sub(sender As Object, e As FormClosedEventArgs) _timer.Dispose()
        AddHandler _timer.Tick, AddressOf Me.OnTimerTick
    End Sub

    Friend ReadOnly Property DownloadedReport As PdfSettingsRecord
        Get
            Return _downloadedReport
        End Get
    End Property

    Private Async Sub InitializeBrowser(sender As Object, e As EventArgs)
        Try
            Await _browser.EnsureCoreWebView2Async()
            If Me.IsDisposed OrElse Me.Disposing Then Return
            AddHandler _browser.CoreWebView2.DownloadStarting, AddressOf Me.OnDownloadStarting
            AddHandler _browser.CoreWebView2.SourceChanged, AddressOf Me.OnSourceChanged
            _browser.CoreWebView2.Navigate(uri:=New Uri(_baseUri, "app/login").ToString())
            _timer.Start()
        Catch ex As Exception When TypeOf ex Is COMException OrElse TypeOf ex Is InvalidOperationException OrElse
                                   TypeOf ex Is WebView2RuntimeNotFoundException
            Me.Fail(message:=$"Could not open CareLink Personal: {ex.Message}")
        End Try
    End Sub

    Private Sub OnSourceChanged(sender As Object, e As CoreWebView2SourceChangedEventArgs)
        Dim current As Uri = Nothing
        If Uri.TryCreate(_browser.CoreWebView2.Source, UriKind.Absolute, current) AndAlso
           (current.Scheme = Uri.UriSchemeHttps OrElse current.Scheme = Uri.UriSchemeHttp) Then
            _site.Text = $"Selected site: {_baseUri.Host}   Current site: {current.Host}"
        Else
            _site.Text = $"Selected site: {_baseUri.Host}   Current site: unavailable"
        End If
    End Sub

    Private Async Sub OnTimerTick(sender As Object, e As EventArgs)
        If _busy OrElse _closing Then Return
        _busy = True
        Try
            If _generationStarted Then
                If _download Is Nothing AndAlso DateTime.UtcNow - _reportStarted > TimeSpan.FromMinutes(2) Then
                    Me.Fail(message:="The report download did not start. The existing PDF was not changed.")
                End If
                Return
            End If

            Dim current As Uri = Nothing
            If Not Uri.TryCreate(_browser.Source?.ToString(), UriKind.Absolute, current) OrElse
               current.Scheme <> Uri.UriSchemeHttps OrElse
               Not String.Equals(current.Host, _baseUri.Host, StringComparison.OrdinalIgnoreCase) OrElse
               Not current.IsDefaultPort Then
                Return
            End If

            If current.AbsolutePath.Equals("/app/dashboard", StringComparison.OrdinalIgnoreCase) Then
                If _reportStarted = DateTime.MinValue Then
                    _browser.CoreWebView2.Navigate(uri:=New Uri(_baseUri, "app/reports").ToString())
                    _reportStarted = DateTime.UtcNow
                ElseIf DateTime.UtcNow - _reportStarted > TimeSpan.FromMinutes(2) Then
                    Me.Fail(message:="The Reports page did not open. The existing PDF was not changed.")
                End If
                Return
            End If

            If Not current.AbsolutePath.Equals("/app/reports", StringComparison.OrdinalIgnoreCase) Then
                _reportStarted = DateTime.MinValue
                _confirmed = False
                Return
            End If
            If _reportStarted = DateTime.MinValue Then _reportStarted = DateTime.UtcNow
            If DateTime.UtcNow - _reportStarted > TimeSpan.FromMinutes(2) Then
                Me.Fail(message:="The report controls did not become ready. The existing PDF was not changed.")
                Return
            End If

            If Not _confirmed Then
                Dim ready As String = Await _browser.CoreWebView2.ExecuteScriptAsync(
                    javaScript:="!!document.querySelector('#reportDeviceSettings') && " &
                                "!!document.querySelector('#p-button-generate-reports')")
                If Me.IsDisposed OrElse Me.Disposing OrElse ready <> "true" Then Return
                Dim answer As DialogResult = MessageBox.Show(
                    owner:=Me,
                    text:=$"Confirm that the CareLink Personal account shown is the account for " &
                          $"'{_userName}'. A different account could overwrite the wrong settings file.",
                    caption:="Confirm CareLink Account",
                    buttons:=MessageBoxButtons.YesNo,
                    icon:=MessageBoxIcon.Question)
                If answer <> DialogResult.Yes Then
                    Me.Close()
                    Return
                End If
                _confirmed = True
            End If

            _status.Text = "Selecting Device Settings and generating the report..."
            _generationStarted = True
            Dim result As String = Await _browser.CoreWebView2.ExecuteScriptAsync(SelectionScript)
            If Me.IsDisposed OrElse Me.Disposing Then Return
            Select Case result
                Case """started"""
                    _reportStarted = DateTime.UtcNow
                    _status.Text = "Waiting for the report download..."
                Case """selecting"""
                    _generationStarted = False
                    _selectionAttempts += 1
                    If _selectionAttempts > 10 Then
                        Me.Fail(message:="Could not select only Device Settings. The existing PDF was not changed.")
                    End If
                Case """waiting"""
                    _generationStarted = False
                Case Else
                    _generationStarted = False
                    Me.Fail(message:="Could not verify the report selection. The existing PDF was not changed.")
            End Select
        Catch ex As Exception When TypeOf ex Is COMException OrElse TypeOf ex Is InvalidOperationException
            Me.Fail(message:=$"Could not generate the report: {ex.Message}")
        Finally
            _busy = False
        End Try
    End Sub

    Private Sub OnDownloadStarting(sender As Object, e As CoreWebView2DownloadStartingEventArgs)
        If Not _generationStarted OrElse _download IsNot Nothing Then
            e.Cancel = True
            Me.Fail(message:="An unexpected download was blocked. The existing PDF was not changed.")
            Return
        End If

        Try
            Directory.CreateDirectory(path:=Path.GetDirectoryName(_destination))
            _downloadPath = Path.Combine(Path.GetDirectoryName(_destination), $".{Guid.NewGuid():N}.pdf")
            e.ResultFilePath = _downloadPath
            e.Handled = True
            _download = e.DownloadOperation
            AddHandler _download.StateChanged, AddressOf Me.OnDownloadStateChanged
        Catch ex As Exception When TypeOf ex Is IOException OrElse TypeOf ex Is UnauthorizedAccessException OrElse
                                   TypeOf ex Is COMException
            e.Cancel = True
            Me.Fail(message:=$"Could not save the report download: {ex.Message}")
        End Try
    End Sub

    Private Sub OnDownloadStateChanged(sender As Object, e As Object)
        If _download.State = CoreWebView2DownloadState.InProgress Then Return
        RemoveHandler _download.StateChanged, AddressOf Me.OnDownloadStateChanged
        Try
            If _download.State <> CoreWebView2DownloadState.Completed Then
                If Not _closing Then
                    MessageBox.Show(owner:=Me, text:=$"The report download failed: {_download.InterruptReason}.",
                                    caption:="Device Settings Report", buttons:=MessageBoxButtons.OK,
                                    icon:=MessageBoxIcon.Error)
                End If
                Return
            End If
            If _closing Then Return

            Dim report As New PdfSettingsRecord(pdfFilePath:=_downloadPath)
            If Not report.IsValid Then
                MessageBox.Show(owner:=Me, text:=report.ParseError,
                                caption:="Invalid Device Settings Report", buttons:=MessageBoxButtons.OK,
                                icon:=MessageBoxIcon.Error)
                Return
            End If

            Dim answer As DialogResult = MessageBox.Show(
                owner:=Me,
                text:=$"The report identifies the patient as '{report.UserName}'. " &
                      $"Is this the correct patient for CareLink user '{_userName}'?",
                caption:="Confirm Device Settings Report",
                buttons:=MessageBoxButtons.YesNo,
                icon:=MessageBoxIcon.Question)
            If answer <> DialogResult.Yes Then Return

            File.Move(sourceFileName:=_downloadPath, destFileName:=_destination, overwrite:=True)
            _downloadedReport = report
            Me.DialogResult = DialogResult.OK
        Catch ex As Exception When TypeOf ex Is IOException OrElse TypeOf ex Is UnauthorizedAccessException OrElse
                                   TypeOf ex Is COMException
            MessageBox.Show(owner:=Me, text:=$"Could not import the report: {ex.Message}",
                            caption:="Device Settings Report", buttons:=MessageBoxButtons.OK,
                            icon:=MessageBoxIcon.Error)
        Finally
            If File.Exists(path:=_downloadPath) Then
                Try
                    File.Delete(path:=_downloadPath)
                Catch ex As Exception When TypeOf ex Is IOException OrElse TypeOf ex Is UnauthorizedAccessException
                    MessageBox.Show(owner:=Me, text:=$"Could not remove the temporary report: {ex.Message}",
                                    caption:="Device Settings Report", buttons:=MessageBoxButtons.OK,
                                    icon:=MessageBoxIcon.Warning)
                End Try
            End If
            _closing = True
            Me.Close()
        End Try
    End Sub

    Private Sub OnFormClosing(sender As Object, e As FormClosingEventArgs)
        _timer.Stop()
        If _download IsNot Nothing AndAlso _download.State = CoreWebView2DownloadState.InProgress Then
            _closing = True
            e.Cancel = True
            _download.Cancel()
        End If
    End Sub

    Private Sub Fail(message As String)
        _timer.Stop()
        MessageBox.Show(owner:=Me, text:=message, caption:="Device Settings Report",
                        buttons:=MessageBoxButtons.OK, icon:=MessageBoxIcon.Error)
        Me.Close()
    End Sub
End Class
