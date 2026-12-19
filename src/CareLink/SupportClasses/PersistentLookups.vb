' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Globalization
Imports System.IO
Imports System.Text.Json
Imports System.Text.RegularExpressions

Public Class PersistentLookups

    Private Shared ReadOnly s_flexTemplates As Dictionary(Of Decimal, NotificationTemplate)

    Private Shared ReadOnly s_legacyTemplates As Dictionary(Of Integer, NotificationTemplate)

    ''' <summary>
    '''  These messages have parameters in (), (units) will be replaced by localized units.
    ''' </summary>
    Private Shared ReadOnly s_notificationMessages As New Dictionary(Of Integer, String) From {
        {2, "Pump Error. Delivery Stopped"},
        {3, "Battery out of limit"},
        {4, "Delivery stopped. Check BG"},
        {5, "Pump battery depleted. Insulin delivery stopped"},
        {6, "Insert battery(triggeredDateTime). Delivery stopped." &
               " Insert a new battery now."},
        {7, "Insulin flow blocked(triggeredDateTime). Check BG. Consider testing keytones.  " &
               "Check reservior and infusion set."},
        {11, "Battery failed(triggeredDateTime). Replace Pump Battery Now."},
        {12, "Auto suspend Limit reached(triggeredDateTime). " &
               "Insulin delivery suspended. No buttons pressed within " &
               "time set in Auto Suspend."},
        {16, "Pump reset. Insulin delivery stopped"},
        {19, "Loading Incomplete During Infusion Set Change(triggeredDateTime)"},
        {24, "Critical Pump Error. Stop Pump Use. Use Other Treatment"},
        {25, "Pump Power Error. Record Settings"},
        {29, "Pump Restarted. Delivery Stopped"},
        {37, "Pump Motor Error. Delivery Stopped"},
        {43, "Pump motor error. Insulin delivery stopped"},
        {50, "Bolus stopped"},
        {51, "Bolus stopped(triggeredDateTime). Cannot resume bolus for cannula fill, " &
                 "(deliveredAmount) of (programmedAmount) U delivered." &
                 $"{vbCrLf}(notDeliveredAmount) U not delivered. " &
                 "If needed, enter values again."},
        {52, "Delivery Limit Exceeded. Check BG"},
        {55, "Pump battery failed. Replace battery"},
        {57, "Pump Battery Not Compatible"},
        {58, "Insert A New AA Battery"},
        {59, "Button error"},
        {61, "Stuck button(triggeredDateTime). Button pressed for more than 3 minutes."},
        {62, "New Notification Received From Pump"},
        {66, "No Reservoir Detected During Infusion Set Change"},
        {69, "Loading incomplete(triggeredDateTime)." &
                 " Restart the Reservoir & Set procedure"},
        {71, "Unknown notification received from pump(triggeredDateTime). " &
                 "Delivered Amount (deliveredAmount)."},
        {73, "Replace Pump Battery Now"},
        {74, "Finish loading"},
        {77, "Pump Settings Error. Delivery Stopped"},
        {81, "Replace pump battery now"},
        {82, "Low Reservoir"},
        {83, "Check BG"},
        {84, "Insert battery(triggeredDateTime). Delivery stopped. " &
                 "Insert a new battery now."},
        {85, "Max fill reached"},
        {86, "Weak battery detected"},
        {87, "Missed bolus"},
        {88, "Silenced sensor alert. Check alarm history"},
        {100, "Bolus Not delivered. Bolus entry timed out before delivery. " &
                 "If bolus was intended, enter values again."},
        {103, "BG Check Reminder"},
        {104, "Battery low pump(triggeredDateTime). Replace battery soon."},
        {105, "Low Reservoir(triggeredDateTime). (unitsRemaining) units remaining. " &
                 "Change reservoir."},
        {107, "Missed Meal Bolus Reminder"},
        {109, "Set change reminder(triggeredDateTime). (lastSetChange) days since" &
                 " last set change. Time to change the infusion set."},
        {110, "Silenced Sensor Alert. Check Alarm History"},
        {113, "Reservoir estimate at (unitsRemaining) U(triggeredDateTime). " &
                 "To ensure insulin delivery, change reservoir."},
        {117, "Active Insulin Cleared"},
        {128, "Sensor grace period starting soon(triggeredDateTime). " &
                 $"Less than (secondaryTimeReminder) before grace periods starts.{vbCrLf}Change sensor soon."},
        {130, "Rewind Required(triggeredDateTime). Delivery stopped. " &
                 "Rewind was required due to pump error. Select OK to continue."},
        {140, "Delivery Suspended. Connect Infusion Set"},
        {775, "Enter BG now(triggeredDateTime). Enter BG to calibrate sensor."},
        {776, "Calibration Not accepted(triggeredDateTime). " &
                 "Wait at least 15 minutes. Wash hands, test BG again and calibrate."},
        {777, "Change Sensor(triggeredDateTime). Sensor not working properly. " &
                 "Insert new sensor."},
        {779, "Recharge Transmitter Now"},
        {780, "Lost sensor signal(triggeredDateTime). Move pump closer to sensor. " &
                 "May take 15 minutes to find signal."},
        {781, "Possible signal interface(triggeredDateTime). " &
                 "Move away from electronic devices. May take 15 minutes to find signal."},
        {784, "Raise Alert(triggeredDateTime). Sensor glucose raising rapidly."},
        {787, "Alert on low (sg) (units)(triggeredDateTime). Low sensor glucose. Check BG."},
        {794, "Sensor expired(triggeredDateTime). Insert New sensor."},
        {795, "Lost Sensor Signal. Check Transmitter"},
        {796, "No Sensor Signal"},
        {797, "Sensor connected(triggeredDateTime). Start new sensor."},
        {798, "Sensor connected(triggeredDateTime). If new sensor, select Start New. " &
                 "If not, select Reconnect."},
        {801, "Sensor updating(triggeredDateTime), Updating will take (sensorUpdateTime). " &
                 $"Monitor BG.{vbCrLf}Entered BGs will not calibrate the sensor, " &
                 "but can still be used for therapy."},
        {802, "Alert on low (sg) (units)(triggeredDateTime)." &
                 " Low sensor glucose. Check BG."},
        {803, "Alert on low (sg) (units)(triggeredDateTime). Low sensor glucose. " &
                 "Insulin delivery suspended since (suspendedSince). Check BG."},
        {805, "Alert before low(triggeredDateTime). " &
                 "Sensor glucose approaching Low Limit. Check BG."},
        {807, "Basal delivery resumed at (secondaryTime) after suspend by sensor, " &
                 "Check BG."},
        {809, "Suspend on low(triggeredDateTime). Delivery stopped. " &
                 "Sensor glucose (sg) (units). Check BG."},
        {811, "Suspend before low. Delivery stopped. " &
                 "Sensor glucose approaching Low Limit. Check BG."},
        {812, "Call for emergency(triggeredDateTime)."},
        {814, "Basal Resumed. SG Still Under Low Limit. Check BG"},
        {815, "Low Limit Changed. Basal Manually Resumed. Check BG"},
        {816, "Alert on high (sg) (units)(triggeredDateTime). High sensor glucose. " &
                 "Check BG."},
        {817, "Alert before high(triggeredDateTime). Sensor glucose approaching " &
                 "High Limit. Check BG."},
        {819, "Auto Mode exit(triggeredDateTime). (basalName) started. " &
                 "Would you Like to review Auto Mode Readiness Screen?"},
        {820, "SmartGuard exit(triggeredDateTime). (basalName) started. " &
                 "Would you Like to review SmartGuard Checklist?"},
        {821, "Enter BG now(triggeredDateTime). SmartGuard has reached the time limit " &
                 "for minimum delivery rate. Enter BG to continue in SmartGuard."},
        {822, "SmartGuard maximum delivery. Auto Mode has been at maximum " &
                 "delivery for 4 hours. Enter BG to continue in SmartGuard."},
        {823, "High Sensor Glucose(triggeredDateTime). BG has been high over 1 hour. " &
                 "Change infusion set. Check Ketones. Monitor BG."},
        {827, "Low Sg (sg) (units)(triggeredDateTime) SG is under (lowLimit). " &
                 "Check BG and treat"},
        {829, "BG required(triggeredDateTime). Enter a New BG for SmartGuard."},
        {831, "Enter BG now(triggeredDateTime). Enter a BG to continue in SmartGuard."},
        {832, "Calibration Required"},
        {833, "Bolus recommended(triggeredDateTime). For (bgValue) (units) entered, " &
                 "a correction bolus is recommended. Select Bolus to program a bolus."},
        {838, "Calibration not accepted(triggeredDateTime).Sensor information is " &
                 "unavailable for up to 2 hours. Entered BGs may not calibrate the " &
                 "sensor but can be used for therapy."},
        {841, "Enter BG now(triggeredDateTime). Enter a BG to continue in SmartGuard."},
        {869, "Reminder time to take (reminderName)."},
        {870, "Recharge transmitter within 24 hours(triggeredDateTime)."}}

    Private Shared ReadOnly s_notificationMessagesFlex As New Dictionary(Of Decimal, String) From {
            {1D, "Urgent low sensor glucose(triggeredDateTime), your sensor glucose is below (sg64)."},
            {1.2D, "Change Infusion Set(triggeredDateTime)."},
            {1.301D, "Pump error restart needed(triggeredDateTime), (alertClearType)"},
            {1.307D, $"Time setting Error(triggeredDateTime), Insulin delivery stopped And SG unavailable.{vbCrLf}" &
                      "Time settings need To be transferred To pump"},
            {1.31D, "Insulin flow blocked(triggeredDateTime), (alertClearType)"},
            {1.312D, "Active insulin reset To 0, Active insulin will be incorrect until(activeInsulinResetTime)."},
            {1.341D, "Insulin delivery stoppped(triggeredDateTime), Reservior and/or infusion set load not complete!"},
            {2.052D, "Instinct Sensor high blood glucose(triggeredDateTime)."},
            {2.209D, $"Check blood glucose With meter(triggeredDateTime),{vbCrLf}" &
                      "Sensor glucose Not available until a BG Is accepted."},
            {2.21D, "Blood glucose Not accepted(triggeredDateTime). Wait at least a 15 minutes before trying again."},
            {3.221D, $"Sensor grace period ending soon(triggeredDateTime), " &
                      "you will need To change your sensor within 12 hours."},
            {2.222D, "Sensor expired(triggeredDateTime). Insert New sensor."},
            {2.253D, "Bolus Not delivered (alertClearType)"},
            {2.35D, "Insulin delivery stopped(triggeredDateTime). (alertClearType)!"},
            {2.5D, $"Reservoir Low(triggeredDateTime). (unitsRemaining) units remaining.{vbCrLf}" &
                      "Change reservoir?"},
            {3.328D, "Change Infusion Set(triggeredDateTime). Rewind required To Resume basal delivery."},
            {3.329D, "Prolonged low sensor glucose?"},
            {3.33D, "Sensor glucose approaching high limit?"},
            {3.331D, "Sensor glucose approaching low limit?"},
            {3.332D, "Sensor glucose raising rapidly?"},
            {3.333D, "Sensor glucose falling rapidly?"},
            {3.334D, "Sensor glucose under low limit?"},
            {3.335D, "Sensor glucose over high limit?"}
            }

    Private Shared ReadOnly s_placeholderRegex As New Regex(pattern:="\(([a-z][A-Za-z0-9]*)\)",
                                                            options:=RegexOptions.CultureInvariant)

    Private ReadOnly _flexErrorFileName As String

    Private ReadOnly _flexErrors As Dictionary(Of Decimal, NotificationTemplate)

    Private ReadOnly _legacyErrorFileName As String

    Private ReadOnly _legacyErrors As Dictionary(Of Integer, NotificationTemplate)

    Private ReadOnly _bundleLock As New Object()
    Private ReadOnly _baseline As NotificationTextBundle
    Private _updatedBundle As NotificationTextBundle

    Friend Sub New(folder As String)
        Directory.CreateDirectory(path:=folder)
        _flexErrorFileName = Path.Combine(folder, "FlexErrors.json")
        _legacyErrorFileName = Path.Combine(folder, "LegacyErrors.json")
        Dim parseKey As Func(Of String, Decimal) =
            Function(key As String)
                Return ParseFlexKey(key)
            End Function
        _flexErrors = LoadDictionary(fileName:=_flexErrorFileName, parseKey)
        _legacyErrors = LoadDictionary(fileName:=_legacyErrorFileName,
                                       parseKey:=Function(key As String)
                                                     Return ParseLegacyKey(key)
                                                 End Function)
        Using stream As Stream = GetType(PersistentLookups).Assembly.GetManifestResourceStream(
            name:="CareLink.ProgramJsonData.Text.json")
            If stream Is Nothing Then
                Throw New InvalidDataException(message:="The packaged notification text bundle is missing.")
            End If
            _baseline = NotificationTextBundle.Load(stream)
        End Using
        Dim cachePath As String = Path.Combine(folder, "NotificationTextCache.json")
        If File.Exists(path:=cachePath) Then
            Try
                Using stream As Stream = File.OpenRead(path:=cachePath)
                    _updatedBundle = NotificationTextBundle.Load(stream)
                End Using
            Catch ex As IOException
                LogMessage(message:=$"Cannot load notification text cache: {ex.Message}", level:=LogLevel.ErrorLevel)
            Catch ex As UnauthorizedAccessException
                LogMessage(message:=$"Cannot load notification text cache: {ex.Message}", level:=LogLevel.ErrorLevel)
            Catch ex As JsonException
                LogMessage(message:=$"Invalid notification text cache: {ex.Message}", level:=LogLevel.ErrorLevel)
            End Try
        End If
    End Sub

    Shared Sub New()
        s_flexTemplates = CreateTemplates(messages:=s_notificationMessagesFlex)
        s_legacyTemplates = CreateTemplates(messages:=s_notificationMessages)
    End Sub

    ''' <summary>
    '''  Loads user notification templates from the project data directory.
    ''' </summary>
    Public Sub New()
        Me.New(folder:=GetProjectDataDirectory())
    End Sub

    Private Shared Function CreateTemplates(Of TKey)(messages As Dictionary(Of TKey, String)) _
            As Dictionary(Of TKey, NotificationTemplate)

        Dim keySelector As Func(Of KeyValuePair(Of TKey, String), TKey) =
            AddressOf DictionaryKey(Of TKey, String)
        Dim elementSelector As Func(Of KeyValuePair(Of TKey, String), NotificationTemplate) =
            Function(pair As KeyValuePair(Of TKey, String))
                Return New NotificationTemplate(message:=pair.Value)
            End Function
        Return messages.ToDictionary(keySelector,
                                     elementSelector)
    End Function

    Private Shared Function LoadDictionary(Of TKey)(fileName As String, parseKey As Func(Of String, TKey)) _
        As Dictionary(Of TKey, NotificationTemplate)

        Dim values As New Dictionary(Of TKey, NotificationTemplate)()
        If Not File.Exists(path:=fileName) Then
            Return values
        End If

        Using document As JsonDocument = JsonDocument.Parse(json:=File.ReadAllText(path:=fileName))
            If document.RootElement.ValueKind <> JsonValueKind.Object Then
                Throw New InvalidDataException(message:=$"The lookup file must contain an object: {fileName}")
            End If
            For Each item As JsonProperty In document.RootElement.EnumerateObject()
                Dim key As TKey = parseKey(arg:=item.Name)
                If item.Value.ValueKind <> JsonValueKind.String OrElse
                   String.IsNullOrWhiteSpace(value:=item.Value.GetString()) Then

                    Dim message As String =
                        $"Invalid message for fault ID {item.Name} in {fileName}."
                    Throw New InvalidDataException(message)
                End If
                If Not values.TryAdd(key, value:=New NotificationTemplate(message:=item.Value.GetString())) Then
                    Throw New InvalidDataException(message:=$"Duplicate fault ID {item.Name} in {fileName}.")
                End If
            Next
        End Using
        Return values
    End Function

    Private Shared Function ParseFlexKey(key As String) As Decimal
        Dim value As Decimal
        If Not Regex.IsMatch(input:=key, pattern:="^[0-9]+(?:\.[0-9]+)?$") OrElse
           Not Decimal.TryParse(s:=key,
                                style:=NumberStyles.AllowDecimalPoint,
                                provider:=CultureInfo.InvariantCulture,
                                result:=value) Then
            Throw New FormatException(message:=$"Invalid Flex fault ID: {key}")
        End If
        Dim parts As String() = key.Split(separator:="."c)
        Dim whole As String = parts(0).TrimStart(trimChar:="0"c)
        If whole.Length = 0 Then
            whole = "0"
        End If
        Dim fraction As String = If(parts.Length = 2,
                                    parts(1).TrimEnd(trimChar:="0"c),
                                    String.Empty)
        Dim normalized As String = $"{whole}{If(fraction.Length > 0,
                                                "." & fraction,
                                                String.Empty)}"
        Const format As String = "0.############################"
        If normalized <> value.ToString(format, provider:=CultureInfo.InvariantCulture) Then
            Throw New FormatException(message:=$"Flex fault ID cannot be represented exactly: {key}")
        End If
        Return value
    End Function

    Private Shared Function ParseLegacyKey(key As String) As Integer
        Dim value As Integer
        If Not Regex.IsMatch(input:=key, pattern:="^[0-9]+$") OrElse
           Not Integer.TryParse(s:=key,
                                style:=NumberStyles.None,
                                provider:=CultureInfo.InvariantCulture,
                                result:=value) Then

            Throw New FormatException(message:=$"Invalid legacy fault ID: {key}")
        End If
        Return value
    End Function

    Friend Function ErrorLookup(faultId As String, Optional resourceKey As String = Nothing) As NotificationTemplate
        Dim template As NotificationTemplate = Nothing
        If Not String.IsNullOrWhiteSpace(value:=faultId) Then
            Dim flexKey As Decimal
            Dim legacyKey As Integer
            If faultId.Contains(value:="."c) AndAlso
               Decimal.TryParse(s:=faultId, style:=NumberStyles.AllowDecimalPoint,
                                provider:=CultureInfo.InvariantCulture, result:=flexKey) Then
                flexKey = ParseFlexKey(key:=faultId)
                If s_flexTemplates.TryGetValue(key:=flexKey, value:=template) OrElse
                   _flexErrors.TryGetValue(key:=flexKey, value:=template) Then
                    Return template
                End If
            ElseIf Integer.TryParse(s:=faultId, style:=NumberStyles.None,
                                    provider:=CultureInfo.InvariantCulture, result:=legacyKey) Then
                If s_legacyTemplates.TryGetValue(key:=legacyKey, value:=template) OrElse
                   _legacyErrors.TryGetValue(key:=legacyKey, value:=template) Then
                    Return template
                End If
            End If
        End If

        If Not String.IsNullOrWhiteSpace(value:=faultId) AndAlso
           Not String.IsNullOrWhiteSpace(value:=resourceKey) AndAlso
           Not NotificationTextBundle.ResourceKeyMatchesFault(resourceKey, faultId) Then
            LogMessage(message:=$"Notification fault ID '{faultId}' conflicts with resource key '{resourceKey}'.",
                       level:=LogLevel.ErrorLevel)
            resourceKey = Nothing
        End If
        If String.IsNullOrWhiteSpace(value:=resourceKey) AndAlso Not String.IsNullOrWhiteSpace(value:=faultId) Then
            Dim matches As HashSet(Of String) = _baseline.GetFaultKeys(faultId)
            SyncLock _bundleLock
                If _updatedBundle IsNot Nothing Then
                    matches.UnionWith(other:=_updatedBundle.GetFaultKeys(faultId))
                End If
            End SyncLock
            If matches.Count = 1 Then
                resourceKey = matches.First()
            End If
        End If
        Dim text As String = Nothing
        SyncLock _bundleLock
            If _updatedBundle IsNot Nothing AndAlso
               _updatedBundle.TryGetMessage(resourceKey, culture:=CultureInfo.CurrentUICulture, message:=text) Then
                Return New NotificationTemplate(message:=text)
            End If
        End SyncLock
        Return If(_baseline.TryGetMessage(resourceKey, culture:=CultureInfo.CurrentUICulture, message:=text),
                  New NotificationTemplate(message:=text),
                  Nothing)
    End Function

    Friend Function HasResourceKey(resourceKey As String) As Boolean
        Dim text As String = Nothing
        SyncLock _bundleLock
            If _updatedBundle IsNot Nothing AndAlso
               _updatedBundle.TryGetMessage(resourceKey, culture:=CultureInfo.CurrentUICulture, message:=text) Then
                Return True
            End If
        End SyncLock
        Return _baseline.TryGetMessage(resourceKey, culture:=CultureInfo.CurrentUICulture, message:=text)
    End Function

    Friend Function HasFaultId(faultId As String) As Boolean
        If _baseline.GetFaultKeys(faultId).Count > 0 Then
            Return True
        End If
        SyncLock _bundleLock
            Return _updatedBundle IsNot Nothing AndAlso _updatedBundle.GetFaultKeys(faultId).Count > 0
        End SyncLock
    End Function

    Friend Sub SetUpdatedBundle(bundle As NotificationTextBundle)
        ArgumentNullException.ThrowIfNull(argument:=bundle)
        SyncLock _bundleLock
            _updatedBundle = bundle
        End SyncLock
    End Sub

    Friend NotInheritable Class NotificationTemplate

        Friend Sub New(message As String)
            Me.Message = message
            Dim selector As Func(Of Match, String) =
                Function(match As Match)
                    Return match.Groups(groupnum:=1).Value
                End Function
            Me.Placeholders = s_placeholderRegex.Matches(input:=message).
                Cast(Of Match)().Select(selector).
                Distinct(Comparer).ToArray()
        End Sub

        Friend ReadOnly Property Message As String
        Friend ReadOnly Property Placeholders As IReadOnlyList(Of String)

        Friend Function Render(values As IReadOnlyDictionary(Of String, String)) As String
            Return s_placeholderRegex.Replace(Me.Message,
                evaluator:=Function(match As Match)
                               Dim value As String = Nothing
                               Dim key As String = match.Groups(groupnum:=1).Value
                               Return If(values.TryGetValue(key, value) AndAlso value IsNot Nothing,
                              value,
                              match.Value)
                           End Function)
        End Function

    End Class
End Class
