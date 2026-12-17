' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Runtime.CompilerServices
Imports System.Security.Cryptography
Imports System.Text
Imports System.Text.Json
Imports System.Text.Json.Nodes

''' <summary>
'''  Provides fingerprints of the patient data used to decide whether the charts
'''  and DataGridViews need to be refreshed.
''' </summary>
''' <remarks>
'''  <para>
'''   The server updates several time based values every minute, but the glucose,
'''   marker, and basal data only change every 5 minutes.
'''  </para>
'''  <para>
'''   The fingerprints ignore the volatile values so unchanged data does not
'''   cause a visible repaint.
'''  </para>
''' </remarks>
Friend Module PatientDataFingerprint

    ''' <summary>
    '''  Values that change on every poll, or that are refreshed
    '''  independently of the charts and grids.
    ''' </summary>
    Private ReadOnly s_volatileKeys As String() =
        {NameOf(PatientDataInfo.ActiveInsulin),
         NameOf(PatientDataInfo.CurrentServerTime),
         NameOf(PatientDataInfo.InfusionRemainingDuration),
         NameOf(PatientDataInfo.LastConduitDateTime),
         NameOf(PatientDataInfo.LastConduitUpdateServerDateTime),
         NameOf(PatientDataInfo.LastMedicalDeviceDataUpdateServerTime),
         NameOf(PatientDataInfo.LastSensorTime),
         NameOf(PatientDataInfo.NotificationHistory),
         NameOf(PatientDataInfo.PumpBannerState)}

    Private Function ComputeNodeHash(json As JsonElement, key As String) As String
        Dim root As JsonObject = ParseRoot(json)
        If root Is Nothing Then
            Return String.Empty
        End If

        Dim node As JsonNode = Nothing
        Dim jsonKey As String = key.GetJsonKey()
        Return If(Not root.TryGetPropertyValue(propertyName:=jsonKey, jsonNode:=node) OrElse node Is Nothing,
                  String.Empty,
                  Hash(text:=node.ToJsonString()))
    End Function

    <Extension>
    Private Function GetJsonKey(key As String) As String
        Return JsonNamingPolicy.CamelCase.ConvertName(name:=key)
    End Function

    Private Function Hash(text As String) As String
        Dim inArray As Byte() =
            SHA256.HashData(source:=Encoding.UTF8.GetBytes(s:=text))
        Return Convert.ToHexString(inArray)
    End Function

    Private Function ParseRoot(json As JsonElement) As JsonObject
        Return If(json.ValueKind <> JsonValueKind.Object,
                  Nothing,
                  TryCast(json.ToJsonNode(), JsonObject))
    End Function

    ''' <summary>
    '''  Gets the fingerprint of the notification history only.
    ''' </summary>
    ''' <param name="json">The patient data to fingerprint.</param>
    ''' <returns>
    '''  A hash string, or <see cref="String.Empty"/> if <paramref name="json"/> has no notifications.
    ''' </returns>
    Friend Function ComputeNotificationHash(json As JsonElement) As String
        Return ComputeNodeHash(json, key:=NameOf(PatientDataInfo.NotificationHistory))
    End Function

    ''' <summary>
    '''  Gets the fingerprint of the sensor glucose readings only.
    ''' </summary>
    ''' <param name="json">The patient data to fingerprint.</param>
    ''' <returns>
    '''  A hash string, or <see cref="String.Empty"/> if <paramref name="json"/> has no readings.
    ''' </returns>
    Friend Function ComputeSgHash(json As JsonElement) As String
        Return ComputeNodeHash(json, key:=NameOf(PatientDataInfo.Sgs))
    End Function

    ''' <summary>
    '''  Gets the fingerprint of all patient data except the volatile values.
    ''' </summary>
    ''' <param name="json">The patient data to fingerprint.</param>
    ''' <returns>
    '''  A hash string, or <see cref="String.Empty"/> if <paramref name="json"/> has no data.
    ''' </returns>
    Friend Function ComputeStableHash(json As JsonElement) As String
        Dim root As JsonObject = ParseRoot(json)
        If root Is Nothing Then
            Return String.Empty
        End If

        For Each key As String In s_volatileKeys
            root.Remove(propertyName:=key.GetJsonKey())
        Next
        Return Hash(text:=root.ToJsonString())
    End Function

End Module
