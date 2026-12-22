' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Globalization
Imports System.IO
Imports System.Runtime.ExceptionServices
Imports System.Text.Json
Imports System.Threading
Imports System.Windows.Forms
Imports CareLink
Imports FluentAssertions
Imports Xunit

<Collection("Sequential")>
Public Class NotificationTextRefreshTests

    Private Const BasalActive As String =
        "Basal BASAL_A is active and delivers 25.5 U per day. Basal BASAL_A may not be safe because it delivers " &
        "significantly more insulin than typically needed. Consult healthcare professional for basal setting. " &
        "Monitor glucose"

    Private Const BasalWarning As String =
        "Basal BASAL_A is delivering significantly more insulin than typically needed and may not be safe. " &
        "Consult healthcare professional"

    Private Const BundleJson As String = "[{""en_US"":{""page.connect.sms.content.ble.alarm.99999"":""New text""}}]"

    Private Const ManualDelivery As String =
        "Basal BASAL_A will deliver 25.5 U per day when active in Manual Mode. Basal BASAL_A may not be safe " &
        "because it delivers significantly more insulin than typically needed. Consult healthcare professional " &
        "for basal settings"

    Private Const ManualWarning As String =
        "When active in Manual Mode, Basal BASAL_A delivers significantly more insulin than typically needed. " &
        "Consult healthcare professional"

    Private Const MissingKey As String = "page.connect.sms.content.ble.alarm.99999"

    Private Const PatientJson As String = "{""notificationHistory"":{""activeNotifications"":[]," &
        """clearedNotifications"":[{""faultId"":""99999"",""additionalInfo"":{""resourceBundleKey"":" &
        """page.connect.sms.content.ble.alarm.99999""}}]}}"

    Private Const SmartGuardExit As String =
        "SmartGuard is no longer active. Basal BASAL_A is active and delivers 25.5 U per day. " &
        "Basal BASAL_A may not be safe because it delivers significantly more insulin than typically needed. " &
        "Consult healthcare professional for basal setting. Monitor glucose"

    Private Const UPerDayKey As String = "UPerDay"

    Private Shared Function CreateFolder() As String
        Dim folder As String =
            Path.Combine(Path.GetTempPath(), $"NotificationTextTests-{Guid.NewGuid():N}")
        Directory.CreateDirectory(path:=folder)
        Return folder
    End Function

    <Fact>
    Public Sub BundlePlaceholders_DoNotDuplicatePatientPossessive()
        Dim folder As String = CreateFolder()
        Dim savedCulture As CultureInfo = CultureInfo.CurrentUICulture
        Dim savedPatient As PatientDataInfo = PatientData
        Try
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(name:="en-US")
            PatientData = New PatientDataInfo With {.FirstName = "Alex", .LastName = "Example"}
            Dim lookups As New PersistentLookups(folder)
            Dim data As New Dictionary(Of String, String)(Comparer) From {
                {"AdditionalInfo:resourceBundleKey",
                "page.connect.sms.content.ble.alarm.-1.001"}}
            Dim message As String = Nothing

            TranslateNotificationMessageId(jsonDictionary:=data,
                                           faultId:=Nothing,
                                           message,
                                           lookups).Should().BeTrue()
            message.Should().Contain(expected:="Is Alex's phone connected to the internet?")
            message.Should().NotContain(unexpected:="Alex's's")
        Finally
            PatientData = savedPatient
            CultureInfo.CurrentUICulture = savedCulture
            Directory.Delete(path:=folder, recursive:=True)
        End Try
    End Sub

    <Fact>
    Public Sub BundlePlaceholders_InsertPatientNameInWearTimeNotification()
        Dim folder As String = CreateFolder()
        Dim savedCulture As CultureInfo = CultureInfo.CurrentUICulture
        Dim savedPatient As PatientDataInfo = PatientData
        Try
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(name:="en-US")
            PatientData = New PatientDataInfo With {
                            .FirstName = "Alex",
                            .LastName = "Example"}

            Dim lookups As New PersistentLookups(folder)
            Dim data As New Dictionary(Of String, String)(Comparer) From {
                {"AdditionalInfo:resourceBundleKey",
                "page.connect.sms.content.instinct.alarm.2.333"}}
            Dim message As String = Nothing

            TranslateNotificationMessageId(jsonDictionary:=data,
                                           faultId:=Nothing,
                                           message,
                                           lookups).Should().BeTrue()
            message.Should().Be(expected:="Pump wear time has been lost. Alex Example will not receive wear time alerts")
        Finally
            PatientData = savedPatient
            CultureInfo.CurrentUICulture = savedCulture
            Directory.Delete(path:=folder, recursive:=True)
        End Try
    End Sub

    <Theory>
    <InlineData("ble")>
    <InlineData("cgm")>
    <InlineData("simpleracc")>
    <InlineData("instinct")>
    Public Sub BundlePlaceholders_InsertPatientNamesInConnectionNotifications(model As String)
        Dim folder As String = CreateFolder()
        Dim savedCulture As CultureInfo = CultureInfo.CurrentUICulture
        Dim savedPatient As PatientDataInfo = PatientData
        Try
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(name:="en-US")
            PatientData = New PatientDataInfo With {
                            .FirstName = "Alex",
                            .LastName = "Example"}
            Dim lookups As New PersistentLookups(folder)
            Dim data As New Dictionary(Of String, String)(Comparer) From {
                {"AdditionalInfo:resourceBundleKey",
                 $"page.connect.sms.content.{model}.alarm.-1.001"}}
            Dim message As String = Nothing

            TranslateNotificationMessageId(jsonDictionary:=data,
                                           faultId:=Nothing,
                                           message,
                                           lookups).Should().BeTrue()
            message.Should().Contain(expected:="Is Alex Example logged in to the app?")
            message.Should().Contain(expected:="Is Alex's phone connected to the internet?")
            message.Should().Contain(expected:="Is Alex's phone in range and connected to the device via Bluetooth")
            message.Should().Contain(expected:="Is Alex's app up to date?")
            message.Should().NotContain(unexpected:="{0}").And.NotContain(unexpected:="{1}").
                And.NotContain(unexpected:="{2}").And.NotContain(unexpected:="{3}")
        Finally
            PatientData = savedPatient
            CultureInfo.CurrentUICulture = savedCulture
            Directory.Delete(path:=folder, recursive:=True)
        End Try
    End Sub

    <Fact>
    Public Sub BundlePlaceholders_LeaveMissingBasalNameVisible()
        Dim folder As String = CreateFolder()
        Dim savedCulture As CultureInfo = CultureInfo.CurrentUICulture
        Try
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(name:="en-US")
            Dim lookups As New PersistentLookups(folder)
            Dim data As New Dictionary(Of String, String)(Comparer) From {
                {"AdditionalInfo:resourceBundleKey",
                 "page.connect.sms.content.ble.780.alarm.122"}}
            Dim message As String = Nothing

            TranslateNotificationMessageId(jsonDictionary:=data,
                                           faultId:=Nothing,
                                           message,
                                           lookups).Should().BeTrue()
            Const expected As String =
                "Basal {0} is delivering significantly more insulin than typically " &
                "needed and may not be safe. Consult healthcare professional"
            message.Should().Be(expected)
        Finally
            CultureInfo.CurrentUICulture = savedCulture
            Directory.Delete(path:=folder, recursive:=True)
        End Try
    End Sub

    <Theory>
    <InlineData("780", "122", BasalWarning)>
    <InlineData("780", "122.001", BasalActive)>
    <InlineData("780", "122.002", SmartGuardExit)>
    <InlineData("780", "123", ManualWarning)>
    <InlineData("780", "123.001", ManualDelivery)>
    <InlineData("nmx7", "122", BasalWarning)>
    <InlineData("nmx7", "122.001", BasalActive)>
    <InlineData("nmx7", "122.002", SmartGuardExit)>
    <InlineData("nmx7", "123", ManualWarning)>
    <InlineData("nmx7", "123.001", ManualDelivery)>
    Public Sub BundlePlaceholders_RenderBasalNameAndDailyRate(model As String, suffix As String, expected As String)
        Dim folder As String = CreateFolder()
        Dim savedCulture As CultureInfo = CultureInfo.CurrentUICulture
        Try
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(name:="en-US")
            Dim lookups As New PersistentLookups(folder)
            Dim resourceKey As String = $"page.connect.sms.content.ble.{model}.alarm.{suffix}"
            Dim data As New Dictionary(Of String, String)(Comparer) From {
                {"AdditionalInfo:resourceBundleKey", resourceKey},
                {"AdditionalInfo:basalName", "BASAL_A"},
                {$"AdditionalInfo:{UPerDayKey}", "25.5"}}
            Dim message As String = Nothing

            TranslateNotificationMessageId(jsonDictionary:=data,
                                           faultId:=Nothing,
                                           message,
                                           lookups).Should().BeTrue()
            message.Should().Be(expected)
        Finally
            CultureInfo.CurrentUICulture = savedCulture
            Directory.Delete(path:=folder, recursive:=True)
        End Try
    End Sub

    <Fact>
    Public Sub BundlePlaceholders_RenderNumericDailyRateFromJsonAdditionalInfo()
        Dim folder As String = CreateFolder()
        Dim savedCulture As CultureInfo = CultureInfo.CurrentUICulture
        Try
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(name:="en-US")
            Dim lookups As New PersistentLookups(folder)
            Dim additionalInfo As New Dictionary(Of String, Object)(Comparer) From {
                {"resourceBundleKey", "page.connect.sms.content.ble.780.alarm.122.001"},
                {"basalName", "BASAL_A"},
                {UPerDayKey, 25.5D}}
            Dim data As New Dictionary(Of String, String)(Comparer) From {
                {"AdditionalInfo", additionalInfo.ToJson()}}
            Dim message As String = Nothing

            TranslateNotificationMessageId(jsonDictionary:=data,
                                           faultId:=Nothing,
                                           message,
                                           lookups).Should().BeTrue()
            message.Should().Be(expected:=BasalActive)
        Finally
            CultureInfo.CurrentUICulture = savedCulture
            Directory.Delete(path:=folder, recursive:=True)
        End Try
    End Sub

    <Theory>
    <InlineData(False)>
    <InlineData(True)>
    Public Sub BundlePlaceholders_RenderSensorUpdateTimeForBothAdditionalInfoForms(flattened As Boolean)
        Dim folder As String = CreateFolder()
        Dim savedCulture As CultureInfo = CultureInfo.CurrentUICulture
        Try
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(name:="en-US")
            Dim lookups As New PersistentLookups(folder)
            Dim data As New Dictionary(Of String, String)(Comparer)
            If flattened Then
                data.Add(key:="AdditionalInfo:resourceBundleKey", value:="page.connect.sms.content.ble.alarm.801.010")
                data.Add(key:="AdditionalInfo:sensorUpdateTime", value:="15:45")
            Else
                data.Add(key:="AdditionalInfo",
                         value:="{""resourceBundleKey"":""page.connect.sms.content.ble.alarm.801.010""," &
                                """sensorUpdateTime"":""15:45""}")
            End If
            Dim message As String = Nothing

            TranslateNotificationMessageId(jsonDictionary:=data,
                                           faultId:=Nothing,
                                           message,
                                           lookups).Should().BeTrue()
            message.Should().Be(expected:="Sensor Updating. Sensor glucose not available until 15:45")
        Finally
            CultureInfo.CurrentUICulture = savedCulture
            Directory.Delete(path:=folder, recursive:=True)
        End Try
    End Sub

    <Fact>
    Public Sub BundlePlaceholders_UseConfiguredActiveInsulinDuration()
        Dim failure As Exception = Nothing
        Dim action As ThreadStart =
            Sub()
                Dim folder As String = CreateFolder()
                Dim savedCulture As CultureInfo = CultureInfo.CurrentUICulture
                Dim savedPatient As PatientDataInfo = PatientData
                Dim savedUser As CurrentUserRecord = CurrentUser
                Dim savedTimeFormat As String = TimeWithMinuteFormat
                Try
                    CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(name:="en-US")
                    PatientData = New PatientDataInfo With {
                        .BgUnits = "MGDL",
                        .MedicalDeviceInformation = New MedicalDeviceInformation With {.ModelNumber = "MMT-1885"}}
                    IsFlexFitReset()
                    CurrentUser = New CurrentUserRecord(userName:="Test", useAdvancedAitDecay:=CheckState.Unchecked) With {
                        .PumpAit = 5.5F}
                    TimeWithMinuteFormat = "HH:mm"
                    Dim lookups As New PersistentLookups(folder)
                    Dim data As New Dictionary(Of String, String)(Comparer) From {
                        {"AdditionalInfo:resourceBundleKey", "page.connect.sms.content.ble.alarm.117.002"},
                        {"AdditionalInfo:dateTime", "2026-04-04T10:15:00Z"}}
                    Dim message As String = Nothing

                    TranslateNotificationMessageId(jsonDictionary:=data,
                                                   faultId:=Nothing,
                                                   message,
                                                   lookups).Should().BeTrue()
                    message.Should().Contain(expected:="15:45 due to a pump error")
                    message.Should().NotContain(unexpected:="{0}")
                Catch ex As Exception
                    failure = ex
                Finally
                    CurrentUser = savedUser
                    PatientData = savedPatient
                    IsFlexFitReset()
                    TimeWithMinuteFormat = savedTimeFormat
                    CultureInfo.CurrentUICulture = savedCulture
                    Directory.Delete(path:=folder, recursive:=True)
                End Try
            End Sub
        Dim thread As New Thread(action) With {.IsBackground = True}
        thread.SetApartmentState(state:=ApartmentState.STA)
        thread.Start()
        thread.Join(millisecondsTimeout:=30000).Should().BeTrue(because:="the notification test must complete")
        If failure IsNot Nothing Then
            ExceptionDispatchInfo.Capture(source:=failure).Throw()
        End If
    End Sub

    <Fact>
    Public Sub BundlePlaceholders_UseUnknownDailyRateWhenMissing()
        Dim folder As String = CreateFolder()
        Dim savedCulture As CultureInfo = CultureInfo.CurrentUICulture
        Try
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(name:="en-US")
            Dim lookups As New PersistentLookups(folder)
            Dim data As New Dictionary(Of String, String)(Comparer) From {
                {"AdditionalInfo:resourceBundleKey", "page.connect.sms.content.ble.780.alarm.122.001"},
                {"AdditionalInfo:basalName", "BASAL_A"}}
            Dim message As String = Nothing

            TranslateNotificationMessageId(jsonDictionary:=data,
                                           faultId:=Nothing,
                                           message,
                                           lookups).Should().BeTrue()
            message.Should().Be(expected:="Basal BASAL_A is active and delivers ?? U per day. " &
                                         "Basal BASAL_A may not be safe because it delivers significantly more " &
                                         "insulin than typically needed. Consult healthcare professional " &
                                         "for basal setting. Monitor glucose")
        Finally
            CultureInfo.CurrentUICulture = savedCulture
            Directory.Delete(path:=folder, recursive:=True)
        End Try
    End Sub

    <Fact>
    Public Sub BundlePlaceholderStub_PreservesTextWhenAdditionalInfoIsMissingOrNull()
        Dim folder As String = CreateFolder()
        Try
            Const bundle As String = "[{""en_US"":{""page.connect.sms.content.ble.alarm.99999"":""At {0}""}}]"
            File.WriteAllText(path:=Path.Combine(folder, "NotificationTextCache.json"), contents:=bundle)
            Dim lookups As New PersistentLookups(folder)
            Const records As String = "[{""faultId"":""99999""},{""faultId"":""99999"",""additionalInfo"":null}]"
            Dim notifications As List(Of Dictionary(Of String, String)) = JsonToListOfDictionary(json:=records)
            notifications.Should().HaveCount(expected:=2)

            For Each notification As Dictionary(Of String, String) In notifications
                Dim message As String = Nothing
                TranslateNotificationMessageId(jsonDictionary:=notification,
                                               faultId:="99999",
                                               message,
                                               lookups).Should().BeTrue()
                message.Should().Be(expected:="At {0}")
            Next
        Finally
            Directory.Delete(path:=folder, recursive:=True)
        End Try
    End Sub

    <Theory>
    <InlineData(False)>
    <InlineData(True)>
    Public Sub BundlePlaceholderStub_PreservesUnmappedValuesAndRendersNamedValues(flattened As Boolean)
        Dim folder As String = CreateFolder()
        Try
            Const bundle As String = "[{""en_US"":{""page.connect.sms.content.ble.alarm.99999"":" &
                """Amount (deliveredAmount) at {0} and {1}""}}]"
            File.WriteAllText(path:=Path.Combine(folder, "NotificationTextCache.json"), contents:=bundle)
            Dim lookups As New PersistentLookups(folder)
            Dim data As New Dictionary(Of String, String)(Comparer)
            If flattened Then
                data.Add(key:="AdditionalInfo:resourceBundleKey", value:=MissingKey)
                data.Add(key:="AdditionalInfo:deliveredAmount", value:="1.2")
            Else
                data.Add(key:="AdditionalInfo",
                         value:="{""resourceBundleKey"":""page.connect.sms.content.ble.alarm.99999""," &
                                """deliveredAmount"":1.2}")
            End If
            Dim message As String = Nothing

            TranslateNotificationMessageId(jsonDictionary:=data,
                                           faultId:="99999",
                                           message,
                                           lookups).Should().BeTrue()
            message.Should().Be(expected:="Amount 1.2 at {0} and {1}")
        Finally
            Directory.Delete(path:=folder, recursive:=True)
        End Try
    End Sub

    <Fact>
    Public Sub BundlePlaceholderStub_ProcessesAdditionalInfoWithoutNamedPlaceholders()
        Dim folder As String = CreateFolder()
        Try
            Const bundle As String = "[{""en_US"":{""page.connect.sms.content.ble.alarm.99999"":""At {0}""}}]"
            File.WriteAllText(path:=Path.Combine(folder, "NotificationTextCache.json"), contents:=bundle)
            Dim lookups As New PersistentLookups(folder)
            Dim data As New Dictionary(Of String, String)(Comparer) From {
                {"AdditionalInfo:resourceBundleKey", MissingKey},
                {"AdditionalInfo", "null"}}
            Dim message As String = Nothing
            Dim act As Action =
                Sub()
                    TranslateNotificationMessageId(jsonDictionary:=data,
                                                   faultId:="99999",
                                                   message,
                                                   lookups)
                End Sub

            act.Should().Throw(Of InvalidOperationException)().
                WithMessage(expectedWildcardPattern:="Notification additional information must be a JSON object.")
        Finally
            Directory.Delete(path:=folder, recursive:=True)
        End Try
    End Sub

    <Fact>
    Public Sub BundleTemplate_Render_ReplacesOnlyAvailablePlaceholdersInOnePass()
        Dim template As New PersistentLookups.NotificationTemplate(
            message:="{0} {1} {0} {{0}} {999999999999999999999} (deliveredAmount)",
            resourceKey:="test.key")
        Dim named As New Dictionary(Of String, String) From {{"deliveredAmount", "{0}"}}
        Dim indexed As New Dictionary(Of Integer, String) From {{0, "(deliveredAmount)"}, {1, Nothing}}

        template.Render(values:=named, bundleValues:=indexed).Should().Be(
            expected:="(deliveredAmount) {1} (deliveredAmount) {{0}} {999999999999999999999} {0}")
    End Sub

    <Fact>
    Public Async Function ConcurrentMissingNotifications_ShareOneRefresh() As Task
        Dim folder As String = CreateFolder()
        Try
            Dim lookups As New PersistentLookups(folder)
            Dim refresh As New NotificationTextRefresh()
            Const creationOptions As TaskCreationOptions = TaskCreationOptions.RunContinuationsAsynchronously
            Dim started As New TaskCompletionSource(Of Boolean)(creationOptions)
            Dim release As New TaskCompletionSource(Of Boolean)(creationOptions)
            Dim count As Integer = 0
            Dim download As Func(Of String, Task) =
                Async Function(path As String)
                    count += 1
                    started.TrySetResult(result:=True)
                    Await release.Task
                    File.WriteAllText(path, contents:=BundleJson)
                End Function
            Dim patient As JsonElement = PatientJson.FromJson(Of JsonElement)()
            Dim first As Task = refresh.RefreshIfMissingAsync(patientData:=patient,
                                                              lookups,
                                                              cacheFolder:=folder,
                                                              download)
            Await started.Task.WaitAsync(timeout:=TimeSpan.FromSeconds(value:=10))
            Dim second As Task = refresh.RefreshIfMissingAsync(patientData:=patient,
                                                               lookups,
                                                               cacheFolder:=folder,
                                                               download)
            release.TrySetResult(result:=True)
            Await Task.WhenAll(first, second).WaitAsync(timeout:=TimeSpan.FromSeconds(value:=10))

            count.Should().Be(expected:=1)
            lookups.HasResourceKey(resourceKey:=MissingKey).Should().BeTrue()
        Finally
            Directory.Delete(path:=folder, recursive:=True)
        End Try
    End Function

    <Fact>
    Public Sub EmbeddedBundle_LeavesUnmappedParametersVisibleForNotificationRecords()
        Dim folder As String = CreateFolder()
        Dim savedCulture As CultureInfo = CultureInfo.CurrentUICulture
        Try
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(name:="en-US")
            Dim lookups As New PersistentLookups(folder)
            Const records As String = "[{""faultId"":""843"",""additionalInfo"":{" &
                """resourceBundleKey"":""page.connect.sms.content.ble.alarm.843.001"",""example"":""value""}}," &
                "{""faultId"":""843"",""cleared"":{},""additionalInfo"":{" &
                """resourceBundleKey"":""page.connect.sms.content.ble.alarm.843.001"",""example"":""value""}}]"
            Dim notifications As List(Of Dictionary(Of String, String)) = JsonToListOfDictionary(json:=records)
            notifications.Should().HaveCount(expected:=2)

            For Each notification As Dictionary(Of String, String) In notifications
                Dim message As String = Nothing
                TranslateNotificationMessageId(jsonDictionary:=notification,
                                               faultId:="843",
                                               message,
                                               lookups).Should().BeTrue()
                message.Should().Be(expected:="One more sensor calibration is needed after {0} " &
                                             "and before SG expires at {1}")
            Next
        Finally
            CultureInfo.CurrentUICulture = savedCulture
            Directory.Delete(path:=folder, recursive:=True)
        End Try
    End Sub

    <Fact>
    Public Async Function InvalidDownload_PreservesExistingCacheAndThrottlesRetries() As Task
        Dim folder As String = CreateFolder()
        Try
            Dim cachePath As String = Path.Combine(folder, "NotificationTextCache.json")
            File.WriteAllText(path:=cachePath, contents:=BundleJson)
            Dim lookups As New PersistentLookups(folder)
            Dim refresh As New NotificationTextRefresh()
            Dim count As Integer = 0
            Dim download As Func(Of String, Task) =
                Function(path As String)
                    count += 1
                    File.WriteAllText(path, contents:="[]")
                    Return Task.CompletedTask
                End Function
            Dim patient As JsonElement =
                "{""lastAlarm"":{""faultId"":""99998""}}".FromJson(Of JsonElement)()
            Dim act As Func(Of Task) =
                Function() refresh.RefreshIfMissingAsync(patientData:=patient, lookups, cacheFolder:=folder, download)

            Await act.Should().ThrowAsync(Of InvalidDataException)()
            Await act()

            count.Should().Be(expected:=1)
            File.ReadAllText(path:=cachePath).Should().Be(expected:=BundleJson)
            lookups.ErrorLookup(faultId:="99999", resourceKey:=MissingKey).Message.Should().Be(expected:="New text")
        Finally
            Directory.Delete(path:=folder, recursive:=True)
        End Try
    End Function

    <Fact>
    Public Sub Lookup_PrefersCuratedFaultAndUsesResourceKeyWhenNoCuratedMessageExists()
        Dim folder As String = CreateFolder()
        Try
            Dim lookups As New PersistentLookups(folder)
            Dim data As New Dictionary(Of String, String)(Comparer) From {
                {"AdditionalInfo", "{""resourceBundleKey"":""page.connect.sms.content.ble.780.alarm.775.001""}"}}
            Dim message As String = Nothing

            TranslateNotificationMessageId(jsonDictionary:=data,
                                           faultId:="817",
                                           message,
                                           lookups).Should().BeTrue()
            message.Should().Contain(expected:="Alert before high")
            TranslateNotificationMessageId(jsonDictionary:=data,
                                           faultId:=Nothing,
                                           message,
                                           lookups).Should().BeTrue()
            message.Should().Contain(expected:="restore sensor glucose")
            TranslateNotificationMessageId(jsonDictionary:=data,
                                           faultId:="99999",
                                           message,
                                           lookups).Should().BeFalse()
        Finally
            Directory.Delete(path:=folder, recursive:=True)
        End Try
    End Sub

    <Fact>
    Public Sub Lookup_RetainsTheSelectedBundleKeyForExplicitAndInferredKeys()
        Dim folder As String = CreateFolder()
        Try
            Const bundle As String = "[{""en_US"":{""page.connect.sms.content.ble.alarm.99999"":""At {0}""}}]"
            File.WriteAllText(path:=Path.Combine(folder, "NotificationTextCache.json"), contents:=bundle)
            Dim lookups As New PersistentLookups(folder)

            lookups.ErrorLookup(faultId:="99999", resourceKey:=MissingKey).ResourceKey.Should().Be(expected:=MissingKey)
            lookups.ErrorLookup(faultId:="99999").ResourceKey.Should().Be(expected:=MissingKey)
            lookups.ErrorLookup(faultId:="51", resourceKey:=MissingKey).ResourceKey.Should().BeNull()
        Finally
            Directory.Delete(path:=folder, recursive:=True)
        End Try
    End Sub

    <Fact>
    Public Async Function MissingKey_RefreshesOnceAndLoadsCachedText() As Task
        Dim folder As String = CreateFolder()
        Try
            Dim lookups As New PersistentLookups(folder)
            Dim refresh As New NotificationTextRefresh()
            Dim count As Integer = 0
            Dim download As Func(Of String, Task) =
                Function(path As String)
                    count += 1
                    File.WriteAllText(path, contents:=BundleJson)
                    Return Task.CompletedTask
                End Function
            Dim patient As JsonElement = PatientJson.FromJson(Of JsonElement)()

            Await refresh.RefreshIfMissingAsync(patientData:=patient, lookups, cacheFolder:=folder, download)
            Await refresh.RefreshIfMissingAsync(patientData:=patient, lookups, cacheFolder:=folder, download)

            count.Should().Be(expected:=1)
            lookups.ErrorLookup(faultId:="99999", resourceKey:=MissingKey).Message.Should().Be(expected:="New text")
            Dim reloaded As New PersistentLookups(folder)
            reloaded.ErrorLookup(faultId:="99999", resourceKey:=MissingKey).Message.Should().Be(expected:="New text")
        Finally
            Directory.Delete(path:=folder, recursive:=True)
        End Try
    End Function

    <Fact>
    Public Sub TextEndpoint_RejectsInsecureOrUnrecognizedUrls()
        Dim insecure As Action = Sub() Client2.GetNotificationTextUri(iconBundleUrl:="http://example.com/resource/icon")
        Dim unknown As Action = Sub() Client2.GetNotificationTextUri(iconBundleUrl:="https://example.com/other/icon")
        insecure.Should().Throw(Of InvalidDataException)()
        unknown.Should().Throw(Of InvalidDataException)()
    End Sub

    <Theory>
    <InlineData("https://example.com/connect/v13/resourcebundle/icon/common/1.0/", "https://example.com/connect/v13/resource/bundles/Text")>
    <InlineData("https://example.com/connect/v13/resource/bundles/icon.zip?token=ignored", "https://example.com/connect/v13/resource/bundles/Text")>
    Public Sub TextEndpoint_UsesEitherIconResourceLayout(iconUrl As String, expected As String)
        Client2.GetNotificationTextUri(iconBundleUrl:=iconUrl).AbsoluteUri.Should().Be(expected)
    End Sub

End Class
