' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.IO
Imports System.Text.Json
Imports CareLink

Friend Module PdfTableBaselineHelpers

    '' <summary>
    '''  Loads the PDF table baseline for the specified file name.
    ''' </summary>
    ''' <param name="fileName">The PDF file name.</param>
    ''' <returns>A dictionary of string tables keyed by table header.</returns>
    Friend Function LoadPdfTableBaseline(fileName As String) As Dictionary(Of String, StringTable)
        Dim baselinePath As String =
            Path.Combine(GetTestDataPath(),
            "PdfTableBaselines",
            $"{Path.GetFileNameWithoutExtension(path:=fileName)}.json")

        Dim json As String = File.ReadAllText(path:=baselinePath)
        Dim data As Dictionary(Of String, List(Of List(Of String))) =
            json.FromJson(Of Dictionary(Of String, List(Of List(Of String))))()
        If data Is Nothing Then
            Throw New InvalidDataException(message:="The PDF table baseline is empty.")
        End If
        Dim result As New Dictionary(Of String, StringTable)(Comparer)
        For Each entry As KeyValuePair(Of String, List(Of List(Of String))) In data
            Dim table As New StringTable()
            For Each row As List(Of String) In entry.Value
                table.Add(r:=New StringTable.Row(columns:=row))
            Next
            result.Add(entry.Key, value:=table)
        Next
        Return result
    End Function

End Module
