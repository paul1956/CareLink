' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.IO
Imports System.Text.Json
Imports System.Threading

Friend NotInheritable Class NotificationTextRefresh
    Private ReadOnly _gate As New SemaphoreSlim(initialCount:=1, maxCount:=1)
    Private _nextAttemptUtc As Date

    Friend Async Function RefreshIfMissingAsync(patientData As JsonElement,
                                                lookups As PersistentLookups,
                                                cacheFolder As String,
                                                download As Func(Of String, Task)) As Task
        Dim missing As List(Of String) = FindMissing(patientData, lookups)
        If missing.Count = 0 Then
            Return
        End If
        Await _gate.WaitAsync().ConfigureAwaitFalse()
        Try
            missing = FindMissing(patientData, lookups)
            If missing.Count = 0 OrElse Date.UtcNow < _nextAttemptUtc Then
                Return
            End If
            _nextAttemptUtc = Date.UtcNow.AddMinutes(value:=5)
            Dim details As String = String.Join(separator:=", ", values:=missing.Distinct(StringComparer.Ordinal))
            LogMessage(message:=$"Notification text missing for: {details}; refreshing resource bundle.",
                       level:=LogLevel.ErrorLevel)
#If DEBUG Then
            If Debugger.IsAttached Then
                Debug.WriteLine(message:=$"Notification text missing: {details}. Refreshing Text.json.")
            End If
#End If
            Directory.CreateDirectory(path:=cacheFolder)
            Dim temporaryPath As String =
                Path.Combine(cacheFolder, $"NotificationText-{Guid.NewGuid():N}.json")
            Try
                Await download(arg:=temporaryPath).ConfigureAwaitFalse()
                Dim bundle As NotificationTextBundle
                Using stream As Stream = File.OpenRead(path:=temporaryPath)
                    bundle = NotificationTextBundle.Load(stream)
                End Using
                Dim cachePath As String = Path.Combine(cacheFolder, "NotificationTextCache.json")
                File.Move(sourceFileName:=temporaryPath, destFileName:=cachePath, overwrite:=True)
                lookups.SetUpdatedBundle(bundle)
                Dim stillMissing As List(Of String) = FindMissing(patientData, lookups)
                If stillMissing.Count > 0 Then
                    LogMessage(message:=$"Notification text still missing after refresh: " &
                               String.Join(separator:=", ", values:=stillMissing.Distinct(StringComparer.Ordinal)),
                               level:=LogLevel.ErrorLevel)
                End If
#If DEBUG Then
                If Debugger.IsAttached Then
                    Debug.WriteLine(message:=$"Notification text refresh completed; unresolved: {stillMissing.Count}.")
                End If
#End If
            Finally
                If File.Exists(path:=temporaryPath) Then
                    File.Delete(path:=temporaryPath)
                End If
            End Try
        Finally
            _gate.Release()
        End Try
    End Function

    Friend Shared Function FindMissing(patientData As JsonElement, lookups As PersistentLookups) As List(Of String)
        Dim missing As New List(Of String)
        If patientData.ValueKind <> JsonValueKind.Object Then
            Return missing
        End If
        Dim alarm As JsonElement
        If patientData.TryGetProperty(propertyName:="lastAlarm", value:=alarm) Then
            AddMissing(notification:=alarm, lookups, missing)
        End If
        Dim history As JsonElement
        If patientData.TryGetProperty(propertyName:="notificationHistory", value:=history) AndAlso
           history.ValueKind = JsonValueKind.Object Then
            For Each propertyName As String In New String() {"activeNotifications", "clearedNotifications"}
                Dim notifications As JsonElement
                If history.TryGetProperty(propertyName, value:=notifications) AndAlso
                   notifications.ValueKind = JsonValueKind.Array Then
                    For Each notification As JsonElement In notifications.EnumerateArray()
                        AddMissing(notification, lookups, missing)
                    Next
                End If
            Next
        End If
        Return missing
    End Function

    Private Shared Sub AddMissing(notification As JsonElement, lookups As PersistentLookups,
                                  missing As List(Of String))
        If notification.ValueKind <> JsonValueKind.Object Then
            Return
        End If
        Dim fault As String = Nothing
        Dim key As String = Nothing
        Dim value As JsonElement
        If notification.TryGetProperty(propertyName:="faultId", value) AndAlso
           value.ValueKind = JsonValueKind.String Then

            fault = value.GetString()
        End If
        Dim info As JsonElement
        If notification.TryGetProperty(propertyName:="additionalInfo", value:=info) AndAlso
           info.ValueKind = JsonValueKind.Object AndAlso
           info.TryGetProperty(propertyName:="resourceBundleKey", value) AndAlso
           value.ValueKind = JsonValueKind.String Then

            key = value.GetString()
        End If
        If Not String.IsNullOrWhiteSpace(value:=key) Then
            If Not lookups.HasResourceKey(resourceKey:=key) Then
                missing.Add(item:=key)
            End If
        ElseIf Not String.IsNullOrWhiteSpace(value:=fault) AndAlso Not lookups.HasFaultId(faultId:=fault) Then
            missing.Add(item:=fault)
        End If
    End Sub

End Class
