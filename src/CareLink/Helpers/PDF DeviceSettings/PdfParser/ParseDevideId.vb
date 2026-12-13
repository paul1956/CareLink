' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Text.RegularExpressions

Friend Module ParseDeviceModel

    Friend Function GetDeviceFamilyAndModel(pageText As String) As PdfDeviceInfo
        Dim deviceFamily As String = String.Empty
        Dim deviceModel As String = String.Empty
        Dim dsIndex As Integer = pageText.IndexOf(value:="Data source", ComparisonType)
        If dsIndex >= 0 Then
            Dim line As String =
                pageText.Substring(startIndex:=dsIndex).SplitLines(Trim:=True)(index:=0)

            Dim miniMedIndex As Integer = line.IndexOf(value:="MiniMed", ComparisonType)
            If miniMedIndex >= 0 Then
                line = line.Substring(startIndex:=miniMedIndex)
#Disable Warning CA1861 ' Avoid constant arrays as arguments
                Dim endOfFamily As Integer = line.IndexOfAny(anyOf:={","c, "("c})
#Enable Warning CA1861 ' Avoid constant arrays as arguments
                deviceFamily =
                    If(endOfFamily >= 0,
                       line.Substring(startIndex:=0, length:=endOfFamily),
                       line).Trim()

                Dim modelPattern As String = "\bMMT-\d{4}\b"
                Dim model As Match = Regex.Match(input:=line,
                                                 pattern:=modelPattern,
                                                 options:=RegexOptions.IgnoreCase)
                If model.Success Then
                    deviceModel = model.Value
                Else
                    Dim selector As Func(Of Match, String) =
                        Function(item As Match)
                            Return item.Value
                        End Function
                    Dim models As String() =
                        Regex.Matches(input:=pageText,
                                      pattern:=modelPattern,
                                      options:=RegexOptions.IgnoreCase).Cast(Of Match)().
                                                                        Select(selector).
                                                                        Distinct(Comparer).
                                                                        ToArray()
                    If models.Length = 1 Then
                        deviceModel = models(0)
                    End If
                End If
            End If
        End If

        Return New PdfDeviceInfo(deviceFamily, deviceModel)
    End Function

End Module
