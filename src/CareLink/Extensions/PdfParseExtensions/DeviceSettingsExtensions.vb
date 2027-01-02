' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Globalization
Imports System.Runtime.CompilerServices
Imports System.Text.RegularExpressions

Friend Module DeviceSettingsExtensions

    <Extension>
    Friend Function GetSingleLineValue(Of T)(line As String,
                                                 key As String,
                                                 Optional endsWith As String = "") As T
        Dim typeOfT As Type = GetType(T)
        If line.StartsWith(value:=key, ComparisonType) Then
            line = line.Replace(oldValue:=key, newValue:="", ComparisonType).Trim
            Dim value As String = line.TruncateAtKeyword(key:=endsWith).Trim()
            If typeOfT Is GetType(String) Then
                Return CType(CObj(value), T)
            End If
            value = value.Split(separator:=" ", Options)(0)
            If typeOfT Is GetType(Single) Then
                value = value.Replace(oldChar:=","c, newChar:=CareLinkDecimalSeparator)
                Return If(IsNumeric(Expression:=value),
                          CType(CObj(value), T),
                          CType(CObj(Single.NaN), T))
            End If
            If typeOfT Is GetType(Integer) Then
                Return If(IsNumeric(Expression:=value),
                          CType(CObj(value), T),
                          CType(CObj(0), T))
            End If
            If typeOfT Is GetType(TimeOnly) Then
                Dim timeOnly As TimeOnly = Nothing
                Return If(TimeOnly.TryParse(s:=value, result:=timeOnly),
                          CType(CObj(timeOnly), T),
                          CType(CObj(Eleven59), T))
            End If
            If typeOfT Is GetType(TimeSpan) Then
                Dim timeSpan As TimeSpan = Nothing
                Return If(TimeSpan.TryParse(s:=value, result:=timeSpan),
                          CType(CObj(timeSpan), T),
                          CType(CObj(ZeroTickSpan), T))
            End If
            If typeOfT Is GetType(Boolean) Then
                Dim bol As Boolean = Nothing
                Return If(Boolean.TryParse(value, result:=bol),
                          CType(CObj(bol), T),
                          CType(CObj(False), T))
            End If
            If typeOfT Is GetType(String) Then
                Return CType(CObj(""), T)
            End If
            If typeOfT Is GetType(Single) Then
                Return CType(CObj(Single.NaN), T)
            End If
            If typeOfT Is GetType(Integer) Then
                Return CType(CObj(0), T)
            End If
            If typeOfT Is GetType(TimeOnly) Then
                Return Nothing
            End If
            If typeOfT Is GetType(TimeSpan) Then
                Return Nothing
            End If
            If typeOfT Is GetType(Boolean) Then
                Return CType(CObj(False), T)
            End If
        End If
        Dim message As String =
            $"Unsupported type '{typeOfT.FullName}' in GetSingleLineValue."
        Throw New ArgumentException(message)
        Return Nothing
    End Function

    <Extension>
    Friend Function GetSingleLineValue(Of T)(sTable As StringTable,
                                                 key As String,
                                                 Optional endsWith As String = "") As T
        Dim typeOfT As Type = GetType(T)
        For Each r As StringTable.Row In sTable.Rows
            Dim v As String = r.Columns(index:=0)
            If v.StartsWith(value:=key) Then
                If Not String.IsNullOrEmpty(value:=endsWith) Then
                    v = v.TrimEnd(suffix:=endsWith)
                End If
                Dim value As String = v.Remove(s:=key).Trim
                If value = v Then
                    value = r.Columns(index:=1)
                End If
                If typeOfT Is GetType(String) Then
                    Return CType(CObj(value), T)
                End If
                value = value.Split(separator:=" ", Options)(0)
                If typeOfT Is GetType(Single) Then
                    value = value.Replace(oldChar:=","c, newChar:=CareLinkDecimalSeparator)
                    Return If(IsNumeric(Expression:=value),
                              CType(CObj(value), T),
                              CType(CObj(Single.NaN), T))
                End If
                If typeOfT Is GetType(Integer) Then
                    Return If(IsNumeric(Expression:=value),
                              CType(CObj(value), T),
                              CType(CObj(0), T))
                End If
                If typeOfT Is GetType(TimeOnly) Then
                    Dim timeOnly As TimeOnly = Nothing
                    Return If(TimeOnly.TryParse(s:=value, result:=timeOnly),
                              CType(CObj(timeOnly), T),
                              CType(CObj(Eleven59), T))
                End If
                If typeOfT Is GetType(TimeSpan) Then
                    Dim timeSpan As TimeSpan = Nothing
                    Return If(TimeSpan.TryParse(s:=value, result:=timeSpan),
                              CType(CObj(timeSpan), T),
                              CType(CObj(ZeroTickSpan), T))
                End If
                If typeOfT Is GetType(Boolean) Then
                    Dim bol As Boolean = Nothing
                    Return If(Boolean.TryParse(value, result:=bol),
                              CType(CObj(bol), T),
                              CType(CObj(False), T))
                End If
            End If
        Next
        If typeOfT Is GetType(String) Then
            Return CType(CObj(""), T)
        End If
        If typeOfT Is GetType(Single) Then
            Return CType(CObj(Single.NaN), T)
        End If
        If typeOfT Is GetType(Integer) Then
            Return CType(CObj(0), T)
        End If
        If typeOfT Is GetType(TimeOnly) Then
            Return Nothing
        End If
        If typeOfT Is GetType(TimeSpan) Then
            Return Nothing
        End If
        If typeOfT Is GetType(Boolean) Then
            Return CType(CObj(False), T)
        End If
        Dim message As String =
            $"Unsupported type '{typeOfT.FullName}' in {NameOf(GetSingleLineValue)}."
        Throw New ArgumentException(message)
    End Function

    ''' <summary>
    '''  Parses a PDF duration expressed as a clock value or a number with a unit.
    ''' </summary>
    ''' <param name="value">The reported duration.</param>
    ''' <returns>The duration represented by <paramref name="value"/>.</returns>
    ''' <exception cref="FormatException">The duration does not have a supported format.</exception>
    Friend Function ParsePdfDuration(value As String) As TimeSpan
        ArgumentNullException.ThrowIfNull(argument:=value)
        Dim text As String = value.Trim()
        Const pattern As String =
            "^(\d+(?::\d{2})?)\s*(days?|hours?|hrs?|h|minutes?|mins?|seconds?|secs?)$"
        Dim match As Match = Regex.Match(input:=text,
                                         pattern,
                                         options:=RegexOptions.IgnoreCase Or RegexOptions.CultureInvariant)
        If match.Success Then
            Dim number As String = match.Groups(groupnum:=1).Value
#Disable Warning CA1308 ' Normalize strings to uppercase
            Dim unit As String =
                match.Groups(groupnum:=2).Value.ToLowerInvariant()
#Enable Warning CA1308 ' Normalize strings to uppercase
            If number.Contains(value:=":"c) Then
                If unit <> "hour" AndAlso
                   unit <> "hours" AndAlso
                   unit <> "hr" AndAlso
                   unit <> "hrs" AndAlso
                   unit <> "h" Then
                    Throw New FormatException(message:=$"Unsupported PDF duration: '{value}'.")
                End If
                Return TimeSpan.Parse(input:=number, formatProvider:=CultureInfo.InvariantCulture)
            End If

            Dim amount As Integer =
                Integer.Parse(s:=number, provider:=CultureInfo.InvariantCulture)
            Select Case unit
                Case "day", "days"
                    Return TimeSpan.FromDays(value:=amount)
                Case "hour", "hours", "hr", "hrs", "h"
                    Return TimeSpan.FromHours(value:=amount)
                Case "minute", "minutes", "min", "mins"
                    Return TimeSpan.FromMinutes(value:=amount)
                Case "second", "seconds", "sec", "secs"
                    Return TimeSpan.FromSeconds(value:=amount)
            End Select
        End If

        If text.Contains(value:=":"c) Then
            Return TimeSpan.Parse(input:=text, formatProvider:=CultureInfo.InvariantCulture)
        End If
        Throw New FormatException(message:=$"Unsupported PDF duration: '{value}'.")
    End Function

    <Extension>
    Public Function EqualCarbRatios(
        deviceCarbRatios As List(Of DeviceCarbRatioRecord),
        carbRatios As List(Of CarbRatioRecord)) As Boolean

        Dim toCarbRatioList As List(Of CarbRatioRecord) = deviceCarbRatios.ToCarbRatioList
        If toCarbRatioList.Count <> carbRatios.Count Then
            Return False
        End If
        For Each e As IndexClass(Of CarbRatioRecord) In toCarbRatioList.WithIndex
            Dim deviceCarbRatio As CarbRatioRecord = e.Value
            If Not deviceCarbRatio.Equals(other:=carbRatios(e.Index)) Then
                Return False
            End If
        Next
        Return True
    End Function

    <Extension>
    Public Function ToCarbRatioList(
        deviceCarbRatios As List(Of DeviceCarbRatioRecord)) As List(Of CarbRatioRecord)

        Dim carbRatios As New List(Of CarbRatioRecord)
        For Each e As IndexClass(Of DeviceCarbRatioRecord) In deviceCarbRatios.WithIndex
            Dim deviceCarbRatio As DeviceCarbRatioRecord = e.Value
            carbRatios.Add(item:=New CarbRatioRecord With {
                .StartTime = deviceCarbRatio.Time,
                .CarbRatio = deviceCarbRatio.Ratio,
                .EndTime = If(e.IsLast,
                              Eleven59,
                              deviceCarbRatios(index:=e.Index + 1).Time)})
        Next
        Return carbRatios
    End Function

End Module
