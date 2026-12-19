' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.IO
Imports System.Text.Json
Imports CareLink
Imports FluentAssertions
Imports Xunit

Public Class NotificationTextRefreshTests
    Private Const MissingKey As String = "page.connect.sms.content.ble.alarm.99999"

    Private Const PatientJson As String = "{""notificationHistory"":{""activeNotifications"":[]," &
        """clearedNotifications"":[{""faultId"":""99999"",""additionalInfo"":{""resourceBundleKey"":" &
        """page.connect.sms.content.ble.alarm.99999""}}]}}"

    Private Const BundleJson As String = "[{""en_US"":{""page.connect.sms.content.ble.alarm.99999"":""New text""}}]"

    <Theory>
    <InlineData("https://example.com/connect/v13/resourcebundle/icon/common/1.0/", "https://example.com/connect/v13/resource/bundles/Text")>
    <InlineData("https://example.com/connect/v13/resource/bundles/icon.zip?token=ignored", "https://example.com/connect/v13/resource/bundles/Text")>
    Public Sub TextEndpoint_UsesEitherIconResourceLayout(iconUrl As String, expected As String)
        Client2.GetNotificationTextUri(iconBundleUrl:=iconUrl).AbsoluteUri.Should().Be(expected)
    End Sub

    <Fact>
    Public Sub TextEndpoint_RejectsInsecureOrUnrecognizedUrls()
        Dim insecure As Action = Sub() Client2.GetNotificationTextUri(iconBundleUrl:="http://example.com/resource/icon")
        Dim unknown As Action = Sub() Client2.GetNotificationTextUri(iconBundleUrl:="https://example.com/other/icon")
        insecure.Should().Throw(Of InvalidDataException)()
        unknown.Should().Throw(Of InvalidDataException)()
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
    Public Sub Lookup_PrefersCuratedFaultAndUsesResourceKeyWhenNoCuratedMessageExists()
        Dim folder As String = CreateFolder()
        Try
            Dim lookups As New PersistentLookups(folder)
            Dim data As New Dictionary(Of String, String)(Comparer) From {
                {"AdditionalInfo", "{""resourceBundleKey"":""page.connect.sms.content.ble.780.alarm.775.001""}"}}
            Dim message As String = Nothing

            TranslateNotificationMessageId(jsonDictionary:=data, faultId:="817", message, lookups).Should().BeTrue()
            message.Should().Contain(expected:="Alert before high")
            TranslateNotificationMessageId(jsonDictionary:=data, faultId:=Nothing, message, lookups).Should().BeTrue()
            message.Should().Contain(expected:="restore sensor glucose")
            TranslateNotificationMessageId(jsonDictionary:=data, faultId:="99999", message, lookups).Should().BeFalse()
        Finally
            Directory.Delete(path:=folder, recursive:=True)
        End Try
    End Sub

    Private Shared Function CreateFolder() As String
        Dim folder As String = Path.Combine(Path.GetTempPath(), $"NotificationTextTests-{Guid.NewGuid():N}")
        Directory.CreateDirectory(path:=folder)
        Return folder
    End Function

End Class
