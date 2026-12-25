' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Text.RegularExpressions

''' <summary>
'''  Provides extension methods and helpers for working with time zones in the application.
''' </summary>
Friend Module TimeZoneExtensions

#Region "Time Zone Helper"

    Private s_pumpTimeZoneInfo As TimeZoneInfo

    Friend Property PumpTimeZoneInfo As TimeZoneInfo
        Get
            Return If(s_pumpTimeZoneInfo, TimeZoneInfo.Local)
        End Get
        Set
            s_pumpTimeZoneInfo = Value
        End Set
    End Property

#End Region

    Private ReadOnly s_ambiguousTimeZones As New HashSet(Of String)(Comparer) From {
        "Australian Eastern Standard Time", "Australian Eastern Daylight Time",
        "Australian Central Standard Time", "Australian Central Daylight Time",
        "Central European Time", "Central European Standard Time", "Central European Summer Time",
        "Eastern European Time", "Eastern European Standard Time", "Eastern European Summer Time",
        "Western European Time", "Hawaii-Aleutian Standard Time", "Samoa Standard Time"}

    Private ReadOnly s_specialKnownTimeZones As New Dictionary(Of String, String)(Comparer) From {
        {"Amazon Standard Time", "SA Western Standard Time"},
        {"Australian Western Standard Time", "W. Australia Standard Time"},
        {"Bolivia Time", "SA Western Standard Time"},
        {"Brasilia Standard Time", "E. South America Standard Time"},
        {"British Summer Time", "GMT Standard Time"},
        {"Coordinated Universal Time", "UTC"},
        {"GMT Daylight Time", "GMT Standard Time"},
        {"Irish Standard Time", "GMT Standard Time"},
        {"Israel Daylight Time", "Israel Standard Time"},
        {"Indian Standard Time", "India Standard Time"},
        {"Japan Standard Time", "Tokyo Standard Time"},
        {"Mitteleuropäische Zeit", "W. Europe Standard Time"},
        {"Moscow Time", "Russian Standard Time"},
        {"New Zealand Daylight Time", "New Zealand Standard Time"},
        {"Western Indonesian Time", "SE Asia Standard Time"}}

    ''' <summary>
    '''  Resolves a server name or Windows ID, returning <see langword="Nothing"/> when it is unknown or ambiguous.
    ''' </summary>
    ''' <param name="timeZoneName">The server name or time-zone ID.</param>
    ''' <param name="mappings">User-selected server-name-to-Windows-ID mappings.</param>
    ''' <returns>The resolved time zone, or <see langword="Nothing"/>.</returns>
    Friend Function CalculateTimeZone(timeZoneName As String,
                                      Optional mappings As IDictionary(Of String, String) = Nothing) As TimeZoneInfo
        If String.IsNullOrWhiteSpace(value:=timeZoneName) Then
            Return Nothing
        End If

        Dim name As String = timeZoneName.Trim()
        Dim mappedId As String = Nothing
        If mappings IsNot Nothing AndAlso mappings.TryGetValue(key:=name, value:=mappedId) Then
            Try
                Return TimeZoneInfo.FindSystemTimeZoneById(id:=mappedId)
            Catch ex As TimeZoneNotFoundException
                Return Nothing
            Catch ex As InvalidTimeZoneException
                Return Nothing
            End Try
        End If

        name = Regex.Replace(input:=name, pattern:="\bStd\b", replacement:="Standard",
                             options:=RegexOptions.IgnoreCase)
        name = Regex.Replace(input:=name, pattern:="\bDst\b", replacement:="Daylight",
                             options:=RegexOptions.IgnoreCase)
        Dim serverName As String = name
        If Not name.Contains(value:="/"c) AndAlso
           Not String.Equals(a:=name, b:="UTC", comparisonType:=StringComparison.OrdinalIgnoreCase) AndAlso
           Not s_specialKnownTimeZones.ContainsKey(key:=name) AndAlso
           Not name.EndsWith(value:=" Time", comparisonType:=StringComparison.OrdinalIgnoreCase) Then
            name &= " Time"
        End If

        If s_ambiguousTimeZones.Contains(item:=name) Then
            Return Nothing
        End If
        Dim isAlias As Boolean = s_specialKnownTimeZones.TryGetValue(key:=name, value:=mappedId)
        If isAlias Then
            name = mappedId
        End If

        Dim match As TimeZoneInfo = Nothing
        If Not isAlias AndAlso Not String.Equals(a:=name, b:=serverName, comparisonType:=StringComparison.OrdinalIgnoreCase) Then
            Try
                match = TimeZoneInfo.FindSystemTimeZoneById(id:=serverName)
            Catch ex As TimeZoneNotFoundException
                ' The server name may omit the Time suffix.
            End Try
        End If
        If match Is Nothing Then
            Try
                match = TimeZoneInfo.FindSystemTimeZoneById(id:=name)
            Catch ex As TimeZoneNotFoundException
                ' Display names are not necessarily Windows IDs.
            End Try
        End If

        If match Is Nothing Then
            For Each zone As TimeZoneInfo In TimeZoneInfo.GetSystemTimeZones()
                If String.Equals(a:=zone.StandardName, b:=name, comparisonType:=StringComparison.OrdinalIgnoreCase) OrElse
                   String.Equals(a:=zone.DaylightName, b:=name, comparisonType:=StringComparison.OrdinalIgnoreCase) Then
                    If match IsNot Nothing Then
                        Return Nothing
                    End If
                    match = zone
                End If
            Next
        End If
        Return match
    End Function

    Friend Function GetTimeZoneNameAtTime(zone As TimeZoneInfo, timestamp As DateTimeOffset) As String
        Return If(zone.IsDaylightSavingTime(timestamp), zone.DaylightName, zone.StandardName)
    End Function

    ''' <summary>
    '''  Gets the local date and time from the pump's configured time zone.
    ''' </summary>
    ''' <returns>
    '''  The pumps current <see cref="Date"/> in the applications local time.
    ''' </returns>
    Public Function LocalPumpTime() As Date
        Return TimeZoneInfo.ConvertTime(dateTime:=Date.Now, destinationTimeZone:=PumpTimeZoneInfo)
    End Function

End Module
