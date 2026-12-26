' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Globalization
Imports System.IO
Imports System.Text.Json

Friend NotInheritable Class NotificationTextBundle
    Private ReadOnly _languages As Dictionary(Of String, Dictionary(Of String, String))
    Private ReadOnly _alarmKeys As New HashSet(Of String)(comparer:=StringComparer.Ordinal)

    Private Sub New(languages As Dictionary(Of String, Dictionary(Of String, String)))
        _languages = languages
        For Each messages As Dictionary(Of String, String) In languages.Values
            For Each key As String In messages.Keys
                If key.Contains(value:=".alarm.", comparisonType:=StringComparison.Ordinal) Then
                    _alarmKeys.Add(item:=key)
                End If
            Next
        Next
    End Sub

    Friend Shared Function Load(stream As Stream) As NotificationTextBundle
        ArgumentNullException.ThrowIfNull(argument:=stream)
        Dim languages As New Dictionary(Of String, Dictionary(Of String, String))(Comparer)
        Using document As JsonDocument = JsonDocument.Parse(utf8Json:=stream)
            If document.RootElement.ValueKind <> JsonValueKind.Array Then
                Throw New InvalidDataException(message:="Notification text bundle must contain an array of locales.")
            End If
            For Each element As JsonElement In document.RootElement.EnumerateArray()
                If element.ValueKind <> JsonValueKind.Object Then
                    Throw New InvalidDataException(message:="Notification text bundle locale must be an object.")
                End If
                For Each locale As JsonProperty In element.EnumerateObject()
                    If locale.Value.ValueKind <> JsonValueKind.Object Then
                        Dim message As String =
                            $"Notification locale '{locale.Name}' must be an object."
                        Throw New InvalidDataException(message)
                    End If
                    Dim messages As New Dictionary(Of String, String)(StringComparer.Ordinal)
                    For Each entry As JsonProperty In locale.Value.EnumerateObject()
                        If entry.Value.ValueKind <> JsonValueKind.String OrElse
                           Not messages.TryAdd(key:=entry.Name, value:=entry.Value.GetString()) Then
                            Throw New InvalidDataException(message:=$"Invalid notification entry '{entry.Name}'.")
                        End If
                    Next
                    If Not languages.TryAdd(key:=locale.Name, value:=messages) Then
                        Throw New InvalidDataException(message:=$"Duplicate notification locale '{locale.Name}'.")
                    End If
                Next
            Next
        End Using
        Dim english As Dictionary(Of String, String) = Nothing
        If Not languages.TryGetValue(key:="en_US", value:=english) OrElse english.Count = 0 Then
            Throw New InvalidDataException(message:="Notification text bundle must contain English messages.")
        End If
        Return New NotificationTextBundle(languages)
    End Function

    Friend Function GetFaultKeys(faultId As String) As HashSet(Of String)
        Dim result As New HashSet(Of String)(StringComparer.Ordinal)
        If String.IsNullOrWhiteSpace(value:=faultId) OrElse
           Not System.Text.RegularExpressions.Regex.IsMatch(input:=faultId, pattern:="^[0-9]+(?:\.[0-9]+)?$") Then
            Return result
        End If
        For Each key As String In _alarmKeys
            If ResourceKeyMatchesFault(resourceKey:=key, faultId) Then
                result.Add(item:=key)
            End If
        Next
        Return result
    End Function

    Friend Shared Function ResourceKeyMatchesFault(resourceKey As String, faultId As String) As Boolean
        If resourceKey.EndsWith(value:=$".{faultId}", comparisonType:=StringComparison.Ordinal) Then
            Return True
        End If
        Dim marker As String = $".alarm.{faultId}."
        If resourceKey.Contains(value:=marker, comparisonType:=StringComparison.Ordinal) Then
            Return True
        End If
        Dim parts As String() = faultId.Split(separator:="."c)
        If parts.Length = 2 Then
            Dim prefix As String = $".alarm.{parts(0)}."
            Dim index As Integer = resourceKey.IndexOf(value:=prefix, comparisonType:=StringComparison.Ordinal)
            If index >= 0 Then
                Dim remainder As String = resourceKey.Substring(startIndex:=index + prefix.Length)
                Dim fraction As String = remainder.Split(separator:="."c)(0)
                Return fraction.TrimEnd(trimChar:="0"c) = parts(1).TrimEnd(trimChar:="0"c)
            End If
        End If
        Return False
    End Function

    Friend Function TryGetMessage(resourceKey As String, culture As CultureInfo, ByRef message As String) As Boolean
        ArgumentNullException.ThrowIfNull(argument:=culture)
        message = Nothing
        If String.IsNullOrWhiteSpace(value:=resourceKey) Then
            Return False
        End If

        Dim current As CultureInfo = culture
        While Not String.IsNullOrEmpty(value:=current.Name)
            Dim messages As Dictionary(Of String, String) = Nothing
            Dim locale As String = current.Name.Replace(oldChar:="-"c, newChar:="_"c)
            If _languages.TryGetValue(key:=locale, value:=messages) AndAlso
               messages.TryGetValue(key:=resourceKey, value:=message) AndAlso
               Not String.IsNullOrWhiteSpace(value:=message) Then
                Return True
            End If
            current = current.Parent
        End While

        Dim fallback As Dictionary(Of String, String) = Nothing
        If _languages.TryGetValue(key:="en_US", value:=fallback) AndAlso
           fallback.TryGetValue(key:=resourceKey, value:=message) AndAlso
           Not String.IsNullOrWhiteSpace(value:=message) Then
            Return True
        End If
        message = Nothing
        Return False
    End Function

End Class
