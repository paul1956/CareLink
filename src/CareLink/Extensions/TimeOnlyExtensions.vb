' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Globalization
Imports System.Runtime.CompilerServices

Friend Module TimeOnlyExtensions

    '' <summary>
    '''  Converts a TimeOnly object to a string in the format "hh:mm tt" (e.g., "02:30 PM").
    ''' </summary>
    ''' <param name="s">The TimeOnly object to convert.</param>
    ''' <returns>
    '''  A string representation of the time in the specified format.
    ''' </returns>
    <Extension>
    Public Function FromTimeOnly(s As TimeOnly) As String
        Dim format As String = If(PatientData?.TimeFormat = "HR_12",
                                  "hh:mm tt",
                                  "HH:mm")

        Return s.ToString(format)
    End Function

    ''' <summary>
    '''  Formats an optional time, or returns <c>N/A</c> when it is unavailable.
    ''' </summary>
    ''' <param name="s">The optional time to format.</param>
    ''' <returns>The formatted time or <c>N/A</c>.</returns>
    <Extension>
    Public Function FromTimeOnly(s As TimeOnly?) As String
        Return If(s.HasValue, s.Value.FromTimeOnly(), "N/A")
    End Function

    ''' <summary>
    '''  Converts a PDF time in 24-hour or 12-hour format to a <see cref="TimeOnly"/> value.
    ''' </summary>
    ''' <param name="s">The time in <c>H:mm</c> or <c>h:mm tt</c> format.</param>
    ''' <returns>A <see cref="TimeOnly"/> value representing the specified time.</returns>
    <Extension>
    Public Function ToTimeOnly(s As String) As TimeOnly
        Dim formats As String() = {"H:mm", "h:mm tt"}

        Return TimeOnly.ParseExact(s,
                                   formats,
                                   provider:=CultureInfo.InvariantCulture,
                                   style:=DateTimeStyles.None)
    End Function

End Module
