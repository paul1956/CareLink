' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Globalization
Imports System.Runtime.CompilerServices
Imports System.Text.RegularExpressions

Friend Module TimeOnlyExtensions

    Private ReadOnly s_pdfTimeFormats As String() = {"H:mm", "h:mm tt"}

    Private Function NormalizePdfTime(value As String) As String
        Dim normalized As String = Regex.Replace(input:=value.Trim().ToUpperInvariant(),
                                                 pattern:="\s*(AM|PM)$",
                                                 replacement:=" $1")
        Return normalized
    End Function

    <Extension>
    Friend Function TryToTimeOnly(s As String, ByRef result As TimeOnly) As Boolean
        If s Is Nothing Then
            result = Nothing
            Return False
        End If
        Dim normalized As String = NormalizePdfTime(value:=s)
        Dim success As Boolean =
            TimeOnly.TryParseExact(s:=normalized,
                                   formats:=s_pdfTimeFormats,
                                   provider:=CultureInfo.InvariantCulture,
                                   style:=DateTimeStyles.None,
                                   result)
        Return success
    End Function

    '' <summary>
    '''  Converts a TimeOnly object to a string in the specified format (e.g., "02:30 PM").
    ''' </summary>
    ''' <param name="s">The TimeOnly object to convert.</param>
    ''' <returns>
    '''  A string representation of the time in the specified format.
    ''' </returns>
    ''' <param name="format">The format string to use for the time values.</param>
    <Extension>
    Public Function FromTimeOnly(s As TimeOnly, format As String) As String
        Return s.ToString(format)
    End Function

    ''' <summary>
    '''  Formats an optional time, or returns <c>N/A</c> when it is unavailable.
    ''' </summary>
    ''' <param name="format">The format string to use for the time values.</param>
    ''' <returns>The formatted time or <c>N/A</c>.</returns>
    <Extension>
    Public Function FromTimeOnly(s As TimeOnly?, format As String) As String
        Return If(s.HasValue,
                  s.Value.FromTimeOnly(format),
                  "N/A")
    End Function

    ''' <summary>
    '''  Converts a PDF time in 24-hour or 12-hour format to a <see cref="TimeOnly"/> value.
    ''' </summary>
    ''' <param name="s">The time in <c>H:mm</c> or <c>h:mm tt</c> format.</param>
    ''' <returns>A <see cref="TimeOnly"/> value representing the specified time.</returns>
    <Extension>
    Public Function ToTimeOnly(s As String) As TimeOnly
        ArgumentNullException.ThrowIfNull(argument:=s)
        Dim normalized As String = NormalizePdfTime(value:=s)
        Dim result As TimeOnly = TimeOnly.ParseExact(s:=normalized,
                                                     formats:=s_pdfTimeFormats,
                                                     provider:=CultureInfo.InvariantCulture,
                                                     style:=DateTimeStyles.None)
        Return result
    End Function

End Module
