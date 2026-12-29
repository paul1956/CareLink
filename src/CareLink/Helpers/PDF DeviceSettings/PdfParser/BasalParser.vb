' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Globalization
Imports System.IO
Imports System.Text.RegularExpressions

Public Module BasalParser

    Private Const TimePat As String = "\d{1,2}:\d{2}\s*[AP]M"

    Private Const OptionsCaseCompiled As RegexOptions =
        RegexOptions.IgnoreCase Or RegexOptions.Compiled

    ' name (U/Hr) start - end value
    Private ReadOnly s_namedRx As New Regex(
        pattern:="(?<name>\S(?:.*?\S)?)\s*(?<active>\(active\))?\s*\(U/(?:Hr|h)\)\s*" &
                 "(?:(?<start>" & TimePat & ")\s*-\s*(?<end>" & TimePat & ")\s*(?<rate>\d+(?:\.\d+)?)|--)",
        options:=OptionsCaseCompiled)

    ' continuation: start - end value
    Private ReadOnly s_rangeRx As New Regex(
        pattern:="^\s*(?<start>" & TimePat & ")\s*-\s*(?<end>" & TimePat & ")\s*(?<rate>\d+(?:\.\d+)?)\s*$",
        options:=OptionsCaseCompiled)

    Private ReadOnly s_splitHeadingRx As New Regex(
            pattern:="^\s*(?<name>\S(?:.*?\S)?)\s*(?<active>\(active\))?\s*\(U/h\)\s+" &
                 "24h\s+total\s+\d+(?:\.\d+)?\s+U\s*$",
        options:=OptionsCaseCompiled)

    Private Function ComputeTotal(rec As NamedBasalRecord, endTexts As List(Of String)) As Double
        Dim total As Double = 0
        For i As Integer = 0 To rec.BasalRates.Count - 1
            Dim startH As Double = rec.BasalRates(index:=i).Time.ToTimeSpan().TotalHours
            Dim endT As TimeOnly =
                TimeOnly.ParseExact(s:=Regex.Replace(input:=endTexts(index:=i).Trim().ToUpperInvariant(),
                                                     pattern:="\s*(AM|PM)",
                                                     replacement:=" $1"),
                                    format:="h:mm tt",
                                    provider:=CultureInfo.InvariantCulture)
            Dim endH As Double = endT.ToTimeSpan().TotalHours
            If endH <= startH Then
                ' 12:00 AM - 12:00 AM = full day
                endH += 24
            End If
            total += (endH - startH) * rec.BasalRates(index:=i).UnitsPerHr
        Next
        Return total
    End Function

    Private Function IsCompleteSplitSchedule(rec As NamedBasalRecord, endTexts As List(Of String)) As Boolean
        Dim currentTime As TimeOnly = TimeOnly.MinValue
        For index As Integer = 0 To rec.BasalRates.Count - 1
            Dim rate As BasalRateRecord = rec.BasalRates(index)
            If Not rate.IsValid OrElse rate.Time <> currentTime Then
                Return False
            End If

            Dim endText As String = Regex.Replace(input:=endTexts(index).Trim().ToUpperInvariant(),
                                                  pattern:="\s*(AM|PM)",
                                                  replacement:=" $1")
            Dim endTime As TimeOnly
            If Not TimeOnly.TryParseExact(s:=endText,
                                          format:="h:mm tt",
                                          provider:=CultureInfo.InvariantCulture,
                                          style:=DateTimeStyles.None,
                                          result:=endTime) Then
                Return False
            End If
            If endTime = TimeOnly.MinValue Then
                Return index = rec.BasalRates.Count - 1
            End If
            If endTime <= currentTime Then
                Return False
            End If
            currentTime = endTime
        Next
        Return False
    End Function

    Private Function MakeRate(startTxt As String, rateTxt As String) As BasalRateRecord
        Dim r As New BasalRateRecord()
        Dim t As TimeOnly
        Dim u As Single
        Dim s As String =
            Regex.Replace(input:=startTxt.Trim().ToUpperInvariant(),
                          pattern:="\s*(AM|PM)",
                          replacement:=" $1")

        If TimeOnly.TryParseExact(s,
                                  format:="h:mm tt",
                                  provider:=CultureInfo.InvariantCulture,
                                  style:=DateTimeStyles.None,
                                  result:=t) AndAlso
           Single.TryParse(s:=rateTxt,
                           style:=NumberStyles.Float,
                           provider:=CultureInfo.InvariantCulture,
                           result:=u) Then
            r.Time = t
            r.UnitsPerHr = u
            r.IsValid = True
        End If
        Return r
    End Function

    Friend Sub RequireActiveValidBasal(basal As PumpBasalRecord)
        ArgumentNullException.ThrowIfNull(argument:=basal)
        If basal.NamedBasal Is Nothing OrElse Not basal.NamedBasal.Values.Any(
            predicate:=
                Function(pattern As NamedBasalRecord)
                    Dim predicate As Func(Of BasalRateRecord, Boolean) =
                           Function(rate As BasalRateRecord)
                               Return rate IsNot Nothing AndAlso rate.IsValid
                           End Function
                    Return pattern IsNot Nothing AndAlso
                           pattern.Active AndAlso
                           pattern.IsValid AndAlso
                           pattern.BasalRates IsNot Nothing AndAlso
                           pattern.BasalRates.Count > 0 AndAlso
                           pattern.BasalRates.All(predicate)
                End Function) Then
            Throw New InvalidDataException(message:="The report has no valid active basal pattern.")
        End If
    End Sub

    Public Function ParseNamedBasals(lines As IEnumerable(Of String)) As Dictionary(Of String, NamedBasalRecord)
        Dim result As New Dictionary(Of String, NamedBasalRecord)(Comparer)
        Dim current As NamedBasalRecord = Nothing
        Dim ends As New Dictionary(Of NamedBasalRecord, List(Of String))
        Dim splitPatterns As New HashSet(Of NamedBasalRecord)()
        Dim splitHeading As Boolean = False

        For Each line As String In lines
            Dim ms As MatchCollection = s_namedRx.Matches(input:=line)
            If ms.Count > 0 Then
                splitHeading = False
                For Each m As Match In ms
                    Dim name As String = m.Groups(groupname:="name").Value.Trim()
                    current = New NamedBasalRecord With {
                        .Active = m.Groups(groupname:="active").Success}
                    ends(key:=current) = New List(Of String)()
                    If m.Groups(groupname:="start").Success Then
                        current.BasalRates.Add(item:=MakeRate(startTxt:=m.Groups(groupname:="start").Value,
                                                              rateTxt:=m.Groups(groupname:="rate").Value))
                        ends(key:=current).Add(item:=m.Groups(groupname:="end").Value)
                    End If
                    If Not result.TryAdd(key:=name, value:=current) Then
                        Throw New InvalidDataException(message:=$"Duplicate basal pattern: {name}.")
                    End If
                Next
            Else
                Dim heading As Match = s_splitHeadingRx.Match(input:=line)
                Dim c As Match = s_rangeRx.Match(input:=line)
                If heading.Success Then
                    Dim name As String = heading.Groups(groupname:="name").Value.Trim()
                    current = New NamedBasalRecord With {
                        .Active = heading.Groups(groupname:="active").Success}
                    ends(key:=current) = New List(Of String)()
                    If Not result.TryAdd(key:=name, value:=current) Then
                        Throw New InvalidDataException(message:=$"Duplicate basal pattern: {name}.")
                    End If
                    splitPatterns.Add(item:=current)
                    splitHeading = True
                ElseIf c.Success AndAlso current IsNot Nothing Then
                    current.BasalRates.Add(item:=MakeRate(startTxt:=c.Groups(groupname:="start").Value,
                                                          rateTxt:=c.Groups(groupname:="rate").Value))
                    ends(key:=current).Add(item:=c.Groups(groupname:="end").Value)
                ElseIf splitHeading Then
                    Throw New InvalidDataException(message:="An unrecognized basal schedule row was found.")
                End If
            End If
        Next

        For Each rec As NamedBasalRecord In result.Values
            If splitPatterns.Contains(item:=rec) AndAlso Not IsCompleteSplitSchedule(rec, endTexts:=ends(key:=rec)) Then
                Throw New InvalidDataException(message:="The basal schedule does not cover a complete day.")
            End If
            Dim predicate As Func(Of BasalRateRecord, Boolean) =
                Function(r As BasalRateRecord) As Boolean
                    Return r.IsValid
                End Function
            rec.IsValid = rec.BasalRates.Count > 0 AndAlso rec.BasalRates.All(predicate)
            If rec.IsValid Then
                rec.Total24Hour =
                    ComputeTotal(rec, endTexts:=ends(key:=rec)).ToString(format:="0.0##",
                                                                         provider:=CultureInfo.InvariantCulture)
            End If
        Next
        Return result
    End Function

End Module
