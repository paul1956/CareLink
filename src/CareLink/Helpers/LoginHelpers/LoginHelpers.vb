' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.ComponentModel
Imports System.Globalization
Imports System.IO
Imports System.Runtime.CompilerServices
Imports System.Text.Json

Friend Module LoginHelpers

    Private ReadOnly s_reportedPatientFields As New HashSet(Of String)(Comparer)
    Private s_loginDialog As LoginDialog

    Public ReadOnly Property LoginDialog As LoginDialog
        Get
            If s_loginDialog Is Nothing OrElse s_loginDialog.IsDisposed Then
                Dim method As Action =
                    Sub()
                        If s_loginDialog Is Nothing OrElse s_loginDialog.IsDisposed Then
                            s_loginDialog = New LoginDialog()
                        End If
                    End Sub
                Invoke(owner:=My.Forms.Form1, method)
            End If
            Return s_loginDialog
        End Get
    End Property

    Public Property CurrentPdf As PdfSettingsRecord

    Private Function LoadPatientFile(path As String) As Boolean
        Try
            Dim json As String = File.ReadAllText(path)
            Using document As JsonDocument = JsonDocument.Parse(json)
                DeserializePatientElement(element:=document.RootElement.Clone(), auditFields:=True)
            End Using
            Return True
        Catch ex As JsonException
            LogMessage(message:=$"Invalid patient data file: {ex.Message}", level:=LogLevel.ErrorLevel)
            MessageBox.Show(text:=$"Unable to load patient data: {ex.Message}",
                            caption:="Invalid patient data file", buttons:=MessageBoxButtons.OK,
                            icon:=MessageBoxIcon.Error)
        Catch ex As IOException
            LogMessage(message:=$"Unable to read patient data file: {ex.Message}", level:=LogLevel.ErrorLevel)
            MessageBox.Show(text:=$"Unable to read patient data file: {ex.Message}",
                            caption:="Patient data file error", buttons:=MessageBoxButtons.OK,
                            icon:=MessageBoxIcon.Error)
        Catch ex As UnauthorizedAccessException
            LogMessage(message:=$"Unable to read patient data file: {ex.Message}", level:=LogLevel.ErrorLevel)
            MessageBox.Show(text:=$"Unable to read patient data file: {ex.Message}",
                            caption:="Patient data file error", buttons:=MessageBoxButtons.OK,
                            icon:=MessageBoxIcon.Error)
        End Try

        Return False
    End Function

    ''' <summary>
    '''  Deserializes the patient data element and updates related global variables.
    ''' </summary>
    Friend Sub DeserializePatientElement(Optional auditFields As Boolean = False)
        DeserializePatientElement(PatientDataElement, auditFields)
    End Sub

    Friend Sub DeserializePatientElement(element As JsonElement, auditFields As Boolean)
        Dim fields As ISet(Of String) =
            If(auditFields,
               New HashSet(Of String)(Comparer),
               Nothing)
        Dim pd As PatientDataInfo = ParsePatientData(element, unknownFields:=fields)
        PatientDataElement = element
        PatientData = pd
        IsFlexFitReset()

        If PatientData.TimeFormat = "HR_12" Then
            TimeWithMinuteFormat = TimeFormatTwelveHourWithMinutes
            TimeWithoutMinuteFormat = TimeFormatTwelveHourWithoutMinutes
        Else
            TimeWithMinuteFormat = TimeFormatMilitaryWithMinutes
            TimeWithoutMinuteFormat = TimeFormatMilitaryWithoutMinutes
        End If

        If fields IsNot Nothing AndAlso fields.Count > 0 Then
            Dim keySelector As Func(Of String, String) =
                Function(field As String)
                    Return field
                End Function
            Dim report As String =
                String.Join(separator:=vbCrLf, values:=fields.OrderBy(keySelector, Comparer))
            If Debugger.IsAttached Then
                Debug.WriteLine(message:=$"Unexpected patient data fields:{Environment.NewLine}{report}")
                Debugger.Break()
            Else
                Dim newFields As New List(Of String)()
                SyncLock s_reportedPatientFields
                    For Each field As String In fields
                        If s_reportedPatientFields.Add(item:=field) Then
                            newFields.Add(item:=field)
                        End If
                    Next
                End SyncLock
                If newFields.Count > 0 Then
                    newFields.Sort(Comparer)
                    report = String.Join(separator:=Environment.NewLine, values:=newFields)
                    LogMessage(message:=$"Unexpected patient data fields:{Environment.NewLine}{report}",
                               level:=LogLevel.ErrorLevel)
                    MessageBox.Show(text:="The patient data contains unrecognized fields. " &
                                          "Please report these field names as a bug; you can continue using the app." &
                                          Environment.NewLine & Environment.NewLine & report,
                                    caption:="Unexpected patient data fields",
                                    buttons:=MessageBoxButtons.OK,
                                    icon:=MessageBoxIcon.Warning)
                End If
            End If
        End If
    End Sub

    ''' <summary>
    '''  Determines whether the Device Settings report is missing or more than 30 days old.
    ''' </summary>
    ''' <param name="path">The path of the stored report.</param>
    ''' <param name="now">The current time, or <see langword="Nothing"/> to use the system clock.</param>
    ''' <returns>
    '''  <see langword="True"/> if a new report should be requested;
    '''  otherwise, <see langword="False"/>.
    ''' </returns>
    Friend Function DeviceSettingsReportNeedsRefresh(path As String, Optional now? As Date = Nothing) As Boolean
        If Not File.Exists(path) Then
            Return True
        End If
        Dim currentTime As Date = If(now, Date.Now)

        Return IsFileOlderThan(path, days:=30, referenceDate:=currentTime)
    End Function

    Friend Function ImportSettingsReport(source As String,
                                         destination As String,
                                         confirmReport As Func(Of PdfSettingsRecord, Boolean)) As PdfSettingsRecord
        Dim destinationDirectory As String = Path.GetDirectoryName(path:=destination)
        Directory.CreateDirectory(path:=destinationDirectory)
        Dim stagingPath As String = Path.Combine(destinationDirectory, $".{Guid.NewGuid():N}.pdf")
        Try
            File.Copy(sourceFileName:=source, destFileName:=stagingPath)
            Dim report As New PdfSettingsRecord(pdfFilePath:=stagingPath)
            If Not report.IsValid Then
                Throw New InvalidDataException(message:=report.ParseError)
            End If
            If Not confirmReport(arg:=report) Then
                Return Nothing
            End If
            File.Move(sourceFileName:=stagingPath,
                      destFileName:=destination,
                      overwrite:=True)
            Return report
        Finally
            If File.Exists(path:=stagingPath) Then
                File.Delete(path:=stagingPath)
            End If
        End Try
    End Function

    ''' <summary>
    '''  Determines whether the network is unavailable.
    ''' </summary>
    ''' <returns>
    '''  <see langword="True"/> if the network is unavailable;
    '''  otherwise, <see langword="False"/>.
    ''' </returns>
    Friend Function NetworkUnavailable() As Boolean
        Return Not My.Computer.Network.IsAvailable
    End Function

    ''' <summary>
    '''  Handles optional login and updates user data based on the specified file load option.
    ''' </summary>
    ''' <param name="owner">The main application form.</param>
    ''' <param name="updateAllTabs">
    '''  <see langword="True"/> to update all tabs after login;
    '''  otherwise, <see langword="False"/>.
    ''' </param>
    ''' <param name="fileToLoad">The file load option to use.</param>
    ''' <returns>
    '''  <see langword="True"/> if login and data update succeeded;
    '''  otherwise, <see langword="False"/>.
    ''' </returns>
    Friend Async Function OptionalLoginUpdateDataAsync(owner As Form1,
                                                       updateAllTabs As Boolean,
                                                       fileToLoad As FileToLoadOptions) As Task(Of Boolean)

        Dim serverTimerEnabled As Boolean = SetServerUpdateTimer(Start:=False)
        owner._livePolling.Reset()
        AutoBasalDeliveryMarkers.Clear()
        IsFlexFitReset()
        ProgramInitialized = False
        Dim fromFile As Boolean
        Select Case fileToLoad
            Case FileToLoadOptions.TestData
                owner._livePollingEnabled = False
                owner.Text = $"{SavedTitle} Using Test Data from 'SampleUserV2Data.json'"
                CurrentDateCulture = New CultureInfo(name:="en-US")
                Dim path As String = GetTestDataPath()
                If Not LoadPatientFile(path) Then
                    SetServerUpdateTimer(Start:=serverTimerEnabled)
                    Return False
                End If
                owner.MenuShowMiniDisplay.Visible = Debugger.IsAttached
                Dim fileDate As Date = File.GetLastWriteTime(path)
                Dim msg As String = fileDate.ToShortDateTime
                Dim isDaylightSavingTime As Boolean = fileDate.IsDaylightSavingTime
                owner.SetLastUpdateTime(msg, suffixMessage:="from file", highLight:=isDaylightSavingTime)
                SetUpCareLinkUser()
                fromFile = True
                owner.TabControlPage1.Visible = True
                owner.TabControlPage2.Visible = True

            Case FileToLoadOptions.Login, FileToLoadOptions.NewUser
                owner.Text = SavedTitle
                Dim retryCount As Integer = 2
                Do While True
                    LoginDialog.LoginSourceAutomatic = fileToLoad
                    Dim result As DialogResult = Await LoginDialog.ShowDialogAsync(owner)
                    Select Case result
                        Case DialogResult.OK
                            Exit Do
                        Case DialogResult.Cancel
                            If Not Debugger.IsAttached Then
                                owner.TabControlPage1.Visible = False
                                owner.TabControlPage2.Visible = False
                            End If
                            SetServerUpdateTimer(Start:=serverTimerEnabled)
                            Return False
                        Case DialogResult.Retry
                            retryCount -= 1
                            If retryCount <= 0 Then
                                MessageBox.Show(text:="Maximum login attempts exceeded.",
                                                caption:="Login Error",
                                                buttons:=MessageBoxButtons.OK,
                                                icon:=MessageBoxIcon.Error)
                                Return False
                            End If
                    End Select
                Loop

                If Form1.Client Is Nothing OrElse Not Form1.Client.LoggedIn Then
                    SetServerUpdateTimer(Start:=True, interval:=RefreshRate1Min)
                    Dim hasErrors As Boolean = True
                    If NetworkUnavailable() Then
                        owner.LoginStatus.ReportLoginStatus(hasErrors,
                                                            lastErrorMessage:="Network Unavailable")
                        Return False
                    ElseIf String.IsNullOrWhiteSpace(value:=LoginDialog.LoginStatus.Text) Then
                        owner.LoginStatus.ReportLoginStatus(hasErrors,
                                                            lastErrorMessage:="")
                        Return False
                    End If

                    Const msg As String = "Last Update time is unknown!"
                    owner.SetLastUpdateTime(msg, suffixMessage:=EmptyString, highLight:=True)
                    Return False
                End If
                Dim lastErrorMessage As String =
                    Await Form1.Client.GetRecentDataAsync(auditPatientFields:=True)
                If Not String.IsNullOrEmpty(value:=lastErrorMessage) Then
                    owner.LoginStatus.ReportLoginStatus(hasErrors:=True, lastErrorMessage)
                    SetServerUpdateTimer(Start:=serverTimerEnabled)
                    Return False
                End If

                owner._livePollingEnabled = True
                If Not IsPatientDataEmpty() Then
                    owner._livePolling.Observe(data:=PatientData,
                                               observationTicks:=Stopwatch.GetTimestamp())
                    If Not My.Settings.CareLinkPartner AndAlso
                       DeviceSettingsReportNeedsRefresh(path:=GetUserPdfPath()) Then

                        RefreshDeviceSettingsReport(owner)
                    End If
                End If
                SetUpCareLinkUser(forceUI:=False)
                SetServerUpdateTimer(Start:=True, interval:=RefreshRate1Min)

                If NetworkUnavailable() Then
                    owner.LoginStatus.ReportLoginStatus(hasErrors:=True,
                                                        lastErrorMessage:="Network Unavailable")
                    Return False
                End If
                owner.LoginStatus.ReportLoginStatus(hasErrors:=IsPatientDataEmpty(),
                                                    lastErrorMessage)
                owner.MenuShowMiniDisplay.Visible = True
                fromFile = False
                owner.TabControlPage1.Visible = True
                owner.TabControlPage2.Visible = True

            Case FileToLoadOptions.LastSaved,
                 FileToLoadOptions.Snapshot

                Dim lastDownloadFileWithPath As String = String.Empty
                Dim fixedPart As String = String.Empty

                Select Case fileToLoad
                    Case FileToLoadOptions.LastSaved
                        owner.Text = $"{SavedTitle} Using Last Saved Data"
                        fixedPart = BaseDownloadName
                        lastDownloadFileWithPath = GetLastDownloadFileWithPath()

                    Case FileToLoadOptions.Snapshot
                        fixedPart = "CareLink"
                        owner.Text = $"{SavedTitle} Using Snapshot Data"
                        Dim path As String = GetProjectDataDirectory()
                        Dim di As New DirectoryInfo(path)
                        Dim keySelector As Func(Of FileInfo, Date) =
                            Function(f As FileInfo) As Date
                                Return f.LastWriteTime
                            End Function

                        Dim selector As Func(Of FileInfo, String) =
                            Function(f As FileInfo) As String
                                Return f.Name
                            End Function

                        Dim fileList As String() =
                            New DirectoryInfo(path).EnumerateFiles(searchPattern:=$"CareLinkSnapshot*.json") _
                                                   .OrderBy(keySelector) _
                                                   .Select(selector).ToArray

                        Using openFileDialog1 As New OpenFileDialog With {
                            .AddExtension = True,
                            .AddToRecent = False,
                            .AutoUpgradeEnabled = True,
                            .CheckFileExists = True,
                            .CheckPathExists = True,
                            .DefaultExt = "json",
                            .Filter = $"Snapshot files (CareLink*.json)|CareLink*.json",
                            .InitialDirectory = path,
                            .Multiselect = False,
                            .ReadOnlyChecked = True,
                            .RestoreDirectory = True,
                            .ShowPreview = False,
                            .SupportMultiDottedExtensions = False,
                            .Title = $"Select CareLink™ saved snapshot to load",
                            .ValidateNames = True}

                            If openFileDialog1.ShowDialog(owner) = DialogResult.OK Then
                                lastDownloadFileWithPath = openFileDialog1.FileName
                                If Not File.Exists(path:=lastDownloadFileWithPath) Then
                                    Return False
                                End If
                            Else
                                Return False
                            End If
                        End Using

                End Select
                If Not LoadPatientFile(path:=lastDownloadFileWithPath) Then
                    SetServerUpdateTimer(Start:=serverTimerEnabled)
                    Return False
                End If
                owner.TabControlPage1.Visible = True
                owner.TabControlPage2.Visible = True
                CurrentDateCulture = lastDownloadFileWithPath.ExtractCulture(fixedPart, fuzzy:=True)
                owner._livePollingEnabled = False
                owner.MenuShowMiniDisplay.Visible = Debugger.IsAttached
                Dim fileDate As Date = File.GetLastWriteTime(path:=lastDownloadFileWithPath)
                Dim isDaylightSavingTime As Boolean = fileDate.IsDaylightSavingTime
                owner.SetLastUpdateTime(msg:=fileDate.ToShortDateTime,
                                        suffixMessage:="from file",
                                        highLight:=isDaylightSavingTime)
                SetUpCareLinkUser()
                fromFile = True
        End Select
        If Form1.Client IsNot Nothing Then
            Form1.Client.PatientPersonalData.InsulinType = CurrentUser.InsulinTypeName
            With owner.DgvCurrentUser
                .InitializeDgv()
                .DataSource = Form1.Client.UserElementDictionary.ToDataSource
            End With
        End If

        owner.PumpAITLabel.Text = CurrentUser.GetPumpAitString
        owner.InsulinTypeLabel.Text = CurrentUser.InsulinTypeName
        If updateAllTabs Then
            owner.UpdateAllTabPages(fromFile)
        End If
        Return True
    End Function

    Friend Function RefreshDeviceSettingsReport(owner As Form) As Boolean
        Dim host As String
        Select Case Form1.Client.ServerRegion
            Case ServerLocation.US
                host = "carelink.minimed.com"
            Case ServerLocation.EU
                host = "carelink.minimed.eu"
            Case ServerLocation.CLINICAL
                host = "carelink-trials.minimed.com"
            Case Else
                Throw New InvalidOperationException(
                    message:=$"Unsupported CareLink server region: {Form1.Client.ServerRegion}.")
        End Select

        Dim answer As DialogResult = MessageBox.Show(
            owner,
            text:=$"Open Microsoft Edge to download a Device Settings report from {host}?" & vbCrLf &
                  "Choose No to continue without refreshing the report.",
            caption:="Refresh Device Settings Report",
            buttons:=MessageBoxButtons.YesNo,
            icon:=MessageBoxIcon.Question)
        If answer <> DialogResult.Yes Then
            Return False
        End If

        Try
            Dim startInfo As New ProcessStartInfo(fileName:="msedge.exe") With {
                .UseShellExecute = True}

            startInfo.ArgumentList.Add(item:=$"https://{host}/app/login")
            Using edge As Process = Process.Start(startInfo)
            End Using
        Catch ex As Win32Exception
            MessageBox.Show(owner,
                            text:=$"Could not open Microsoft Edge: {ex.Message}",
                            caption:="Device Settings Report",
                            buttons:=MessageBoxButtons.OK,
                            icon:=MessageBoxIcon.Error)
            Return False
        End Try

        Dim text As String =
            "In Edge, sign in to CareLink Personal and open Reports. Select only Device Settings." & vbCrLf &
            "Click Generate Reports, and download the PDF." & vbCrLf &
            "Return here and click OK when the download is complete, then select the downloaded PDF. " &
            "Click Cancel to continue without refreshing."
        answer = MessageBox.Show(owner,
                                 text,
                                 caption:="Download Device Settings Report",
                                 buttons:=MessageBoxButtons.OKCancel,
                                 icon:=MessageBoxIcon.Information)
        If answer <> DialogResult.OK Then
            Return False
        End If

        Using fileDialog As New OpenFileDialog With {
            .AddToRecent = False,
            .CheckFileExists = True,
            .DefaultExt = "pdf",
            .Filter = "PDF files (*.pdf)|*.pdf",
            .InitialDirectory = GetDownloadsDirectory(),
            .Multiselect = False,
            .RestoreDirectory = True,
            .Title = "Select the downloaded Device Settings report"}
            If fileDialog.ShowDialog(owner) <> DialogResult.OK Then
                Return False
            End If
            Try
                Dim confirmReport As Func(Of PdfSettingsRecord, Boolean) =
                    Function(selectedReport As PdfSettingsRecord) As Boolean
                        Dim text1 As String =
                            $"The report identifies the patient as '{selectedReport.UserName}'. " &
                            $"Is this the correct patient for CareLink user '{GetUserName()}'?"
                        Return MessageBox.Show(owner,
                                               text:=text1,
                                               caption:="Confirm Device Settings Report",
                                               buttons:=MessageBoxButtons.YesNo,
                                               icon:=MessageBoxIcon.Question) = DialogResult.Yes
                    End Function
                Dim report As PdfSettingsRecord =
                    ImportSettingsReport(source:=fileDialog.FileName,
                                         destination:=GetUserPdfPath(),
                                         confirmReport)
                If report Is Nothing Then
                    Return False
                End If
                CurrentPdf = report
                Return True
            Catch ex As InvalidDataException
                MessageBox.Show(owner, text:=ex.Message,
                                caption:="Invalid Device Settings Report", buttons:=MessageBoxButtons.OK,
                                icon:=MessageBoxIcon.Error)
            Catch ex As IOException
                MessageBox.Show(owner, text:=$"Could not import the report: {ex.Message}",
                                caption:="Device Settings Report", buttons:=MessageBoxButtons.OK,
                                icon:=MessageBoxIcon.Error)
            Catch ex As UnauthorizedAccessException
                MessageBox.Show(owner, text:=$"Could not import the report: {ex.Message}",
                                caption:="Device Settings Report", buttons:=MessageBoxButtons.OK,
                                icon:=MessageBoxIcon.Error)
            End Try
        End Using
        Return False
    End Function

    ''' <summary>
    '''  Sets the last update time and time zone information on the main form's status bar.
    ''' </summary>
    ''' <param name="form1">The main application form.</param>
    ''' <param name="msg">The message to display for the last update time.</param>
    ''' <param name="suffixMessage">The suffix message for the time zone label.</param>
    ''' <param name="highLight">
    '''  <see langword="True"/> to highlight the status label;
    '''  otherwise, <see langword="False"/>.
    ''' </param>
    ''' <param name="isDaylightSavingTime">
    '''  <see langword="Nothing"/> if unknown;
    '''  otherwise, <see langword="True"/> or <see langword="False"/>.
    ''' </param>
    <Extension>
    Friend Sub SetLastUpdateTime(form1 As Form1,
                                 Optional msg As String = Nothing,
                                 Optional suffixMessage As String = EmptyString,
                                 Optional highLight As Boolean = False,
                                 Optional isDaylightSavingTime? As Boolean = Nothing)

        With form1.StripStatusLastUpdateTime
            If Not String.IsNullOrWhiteSpace(value:=msg) Then
                .Text = msg
            End If
            If highLight Then
                .ForeColor = GetGraphLineColor(key:="High Alert")
                .BackColor = .ForeColor.ContrastingColor()
            Else
                .BackColor = form1.MenuStrip1.BackColor
                .ForeColor = form1.MenuStrip1.ForeColor
            End If
        End With

        With form1.StripStatusTimeZoneToolLabel
            .Text = String.Empty
            .ForeColor = form1.MenuStrip1.ForeColor
            If isDaylightSavingTime IsNot Nothing Then
                If Not String.IsNullOrWhiteSpace(value:=PatientData?.ClientTimeZoneName) Then
                    Dim timeZoneInfo As TimeZoneInfo = PumpTimeZoneInfo
                    Dim dst As String =
                        If(isDaylightSavingTime,
                           timeZoneInfo.DaylightName,
                           timeZoneInfo.StandardName)

                    .Text = $"{dst} {suffixMessage}".Trim
                End If
            End If
        End With

    End Sub

    ''' <summary>
    '''  Starts or stops the server update timer.
    ''' </summary>
    ''' <param name="Start">
    '''  <see langword="True"/> to start the timer;
    '''  otherwise, <see langword="False"/> to stop it.
    ''' </param>
    ''' <param name="interval">
    '''  The timer interval in milliseconds. Default is -1 (no change).
    ''' </param>
    ''' <returns>
    '''  <see langword="True"/> if the timer was running before the call;
    '''  otherwise, <see langword="False"/>.
    ''' </returns>
    Friend Function SetServerUpdateTimer(Start As Boolean, Optional interval As Integer = -1) As Boolean
        GC.Collect()
        GC.WaitForPendingFinalizers()
        ReportMemory()

        If Start Then
            If interval > -1 AndAlso Form1.ServerUpdateTimer.Interval <> interval Then
                Form1.ServerUpdateTimer.Interval = interval
            End If
            Form1.ServerUpdateTimer.Start()
            Return True
        Else
            If Form1.ServerUpdateTimer.Enabled Then
                Form1.ServerUpdateTimer.Stop()
                Return True
            End If
        End If
        Return False
    End Function

    ''' <summary>
    '''  Loads and deserializes the user settings from JSON file.
    ''' </summary>
    Friend Sub SetUpCareLinkUser()
        Dim path As String = GetUserSettingsPath()
        Dim json As String = File.ReadAllText(path)
        Dim result As CurrentUserRecord
        Try
            result = json.FromJson(Of CurrentUserRecord)()
        Catch ex As Exception
            result = Nothing
        End Try
        CurrentUser = result
    End Sub

    ''' <summary>
    '''  Loads and optionally updates the user settings, prompting the user if necessary.
    ''' </summary>
    ''' <param name="forceUI">
    '''  <see langword="True"/> to force the user interface for updating settings;
    '''  otherwise, <see langword="False"/>.
    ''' </param>
    '''
    Friend Sub SetUpCareLinkUser(forceUI As Boolean)
        Dim carbRatios As New List(Of CarbRatioRecord)
        Dim currentUserUpdateNeeded As Boolean = False
        Dim ait As Single = 2
        Dim currentTarget As Single
        Dim useAdvancedAitDecay As CheckState
        Select Case True
            Case Is700Series()
                useAdvancedAitDecay = CheckState.Indeterminate
            Case IsFlexFit()
                useAdvancedAitDecay = CheckState.Unchecked
            Case Else
                useAdvancedAitDecay = CheckState.Checked
        End Select
        Dim mdi As MedicalDeviceInformation = PatientData.MedicalDeviceInformation
        Dim pdfFilePath As String = GetUserPdfPath()
        Dim userSettingsFileFullPath As String = GetUserSettingsPath()
        Try
            Dim newUser As Boolean = CurrentUser Is Nothing
            If newUser Then
                If IsFlexFit() Then
                    If CurrentUser Is Nothing Then
                        CurrentUser = New CurrentUserRecord(userName:=GetUserName(),
                                                            useAdvancedAitDecay:=CheckState.Checked)
                    End If
                    currentTarget = If(NativeMmolL,
                                       MmolL5Target,
                                       MmDl90Target)
                    CurrentUser.CurrentTarget = currentTarget
                    CurrentUser.InsulinRealAit = 3
                    CurrentUser.PumpAit = ait
                    CurrentUser.InsulinTypeName = $"Lyumjev{RegisteredTrademark}"
                    carbRatios.Add(item:=New CarbRatioRecord With {
                        .StartTime = New TimeOnly(hour:=0, minute:=0),
                        .CarbRatio = 5,
                        .EndTime = Eleven59})
                    CurrentUser.CarbRatios = carbRatios
                Else
                    Dim newPdfFile As Boolean = False
                    Dim pdfLoaded As Boolean = False
                    If File.Exists(path:=userSettingsFileFullPath) Then
                        Dim element As JsonElement = ReadJsonElementFromFile(path:=userSettingsFileFullPath)
                        If Not element.IsEmpty Then
                            Dim cur As CurrentUserRecord = Nothing
                            Try
                                cur = element.FromJson(Of CurrentUserRecord)
                            Catch ex As Exception
                                cur = Nothing
                            End Try
                            CurrentUser = cur
                        End If

                        If CurrentUser.InsulinRealAit = 0 Then
                            CurrentUser.InsulinRealAit = s_insulinTypes.Values(index:=0).AitHours
                        End If
                        If String.IsNullOrWhiteSpace(value:=CurrentUser.InsulinTypeName) Then
                            CurrentUser.InsulinTypeName = s_insulinTypes.Keys(index:=0)
                        End If

                        If File.Exists(path:=pdfFilePath) Then
                            Dim lastWriteTime As Date =
                                File.GetLastWriteTime(path:=userSettingsFileFullPath)
                            newPdfFile =
                                Not IsFileReadOnly(path:=userSettingsFileFullPath) AndAlso
                                  File.GetLastWriteTime(path:=pdfFilePath) > lastWriteTime
                        Else
                            While Not File.Exists(path:=pdfFilePath)
                                If MsgBox(
                                    heading:=$"No Device Setting PDF file exists!",
                                    prompt:="Do you want to load one now, if not the program will exit?",
                                    buttonStyle:=MsgBoxStyle.OkCancel,
                                    title:="Missing PDF Device Settings File") = MsgBoxResult.Cancel Then
                                    End
                                End If

                                Form1.MenuStartManuallyImportDeviceSettings.PerformClick()

                                newPdfFile = True
                                Debugger.Break()
                            End While
                        End If
                        If Not newPdfFile Then
                            ' If the PDF file exists and is valid, load it without prompting
                            ' the user.
                            CursorStarted(owner:=My.Forms.Form1, pumpMessages:=True)
                            CurrentPdf = New PdfSettingsRecord(pdfFilePath)
                            pdfLoaded = True
                        End If
                    Else
                        CurrentUser = New CurrentUserRecord(userName:=GetUserName(), useAdvancedAitDecay)
                        currentUserUpdateNeeded = True
                    End If

                    CursorStarted(owner:=My.Forms.Form1, pumpMessages:=True)
                    If (Form1.Client IsNot Nothing AndAlso Not My.Settings.CareLinkPartner) OrElse newPdfFile Then
                        CurrentPdf = New PdfSettingsRecord(pdfFilePath)
                        pdfLoaded = True

                        If CurrentPdf.IsValid Then
                            If CurrentUser.PumpAit <> CurrentPdf.Bolus.BolusWizard.ActiveInsulinTime Then
                                currentUserUpdateNeeded = True
                            End If
                            ait = CurrentPdf.Bolus.BolusWizard.ActiveInsulinTime
                            If CurrentUser.CurrentTarget <> CurrentPdf.SmartGuard.Target Then
                                currentUserUpdateNeeded = True
                            End If
                            currentTarget = CurrentPdf.SmartGuard.Target
                            Dim deviceCarbRatios As List(Of DeviceCarbRatioRecord) =
                                CurrentPdf.Bolus.DeviceCarbohydrateRatios

                            If Not deviceCarbRatios.EqualCarbRatios(CurrentUser.CarbRatios) Then
                                currentUserUpdateNeeded = True
                            End If
                            carbRatios = deviceCarbRatios.ToCarbRatioList
                        End If
                    End If
                    If pdfLoaded AndAlso Not CurrentPdf.IsValid Then
                        MsgBox(heading:="Device Settings PDF file is invalid",
                               prompt:=CurrentPdf.ParseError,
                               buttonStyle:=MsgBoxStyle.OkOnly,
                               title:="Invalid Settings PDF File")
                        forceUI = True
                    End If
                End If
            End If
            If currentUserUpdateNeeded OrElse forceUI Then
                Using f As New InitializePumpSettingsDialog(CurrentUserRecord:=CurrentUser, newUser)
                    Dim result As DialogResult = f.ShowDialog(owner:=My.Forms.Form1)
                    If result = DialogResult.OK Then
                        currentUserUpdateNeeded =
                            currentUserUpdateNeeded OrElse Not CurrentUser.Equals(other:=f.CurrentUser)
                        CurrentUser = f.CurrentUser.Clone
                    End If
                End Using
            End If
            If currentUserUpdateNeeded OrElse Not File.Exists(path:=userSettingsFileFullPath) Then
                Dim cuJson As String
                Try
                    cuJson = CurrentUser.ToJson()
                    File.WriteAllTextAsync(path:=userSettingsFileFullPath, contents:=cuJson)
                Catch ex As Exception
                    Dim message As String =
                        $"ERROR: failed serializing CurrentUser to {userSettingsFileFullPath}: {ex.Message}"
                    Debug.WriteLine(message)
                End Try
            Else
                TouchFile(path:=userSettingsFileFullPath)
            End If
        Finally
            My.Forms.Form1.CursorFinished(pumpMessages:=True)
        End Try
    End Sub

    ''' <summary>
    '''  Converts a <see cref="Dictionary(Of String, JsonElement)"/> to a
    '''  <see cref="List(Of KeyValuePair(Of String, String))"/>.
    ''' </summary>
    ''' <param name="dic">The <see cref="Dictionary(Of String, JsonElement)"/> to convert.</param>
    ''' <returns>
    '''  A listOfMissingItems of key-value pairs where the value is converted to a <see langword="String"/>.
    ''' </returns>
    <Extension>
    Friend Function ToDataSource(dic As Dictionary(Of String, JsonElement)) As List(Of KeyValuePair(Of String, String))
        Dim dataSource As New List(Of KeyValuePair(Of String, String))
        For Each kvp As KeyValuePair(Of String, JsonElement) In dic
            Dim item As KeyValuePair(Of String, String) =
                KeyValuePair.Create(kvp.Key, value:=kvp.Value.ElementToString())
            dataSource.Add(item)
        Next
        Return dataSource
    End Function

    ''' <summary>
    '''  Converts a PNG <see cref="Bitmap"/> to an <see cref="Icon"/>
    '''  object (with 32x32 size).
    ''' </summary>
    ''' <param name="original">The <see cref="Bitmap"/> to convert.</param>
    ''' <returns>
    '''  An <see cref="Icon"/> object created from the bitmap.
    ''' </returns>
    Public Function PngBitmapToIcon(original As Bitmap) As Icon
        ' Optionally resize to 32x32 for best icon compatibility
        Using resizedBmp As New Bitmap(original, newSize:=New Size(width:=32, height:=32))
            Return Icon.FromHandle(handle:=resizedBmp.GetHicon())
        End Using
    End Function

End Module
