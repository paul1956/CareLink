' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.IO
Imports System.Reflection

Public Module PdfSettingsParserRoot

    ''' <summary>
    '''  Top-level parser facade that dispatches to format-specific parsers
    '''  and populates a PdfSettingsRecord instance.
    ''' </summary>
    Friend Sub Parse(record As PdfSettingsRecord, pdfFilePath As String)
        If Not File.Exists(path:=pdfFilePath) Then
            Throw New FileNotFoundException(message:="PDF file not found", fileName:=pdfFilePath)
        End If

        Dim pageText As String = ExtractPdfPigLayoutText(filePath:=pdfFilePath, startPageNumber:=0, endPageNumber:=1)
        If Not pageText.Contains(value:="Device Settings", ComparisonType) Then
            Throw New InvalidDataException(message:="The PDF is not a supported device settings report.")
        End If

        Dim deviceFamilyAndModel As PdfDeviceInfo = GetDeviceFamilyAndModel(pageText)
        If String.IsNullOrWhiteSpace(value:=deviceFamilyAndModel.Family) OrElse
           String.IsNullOrWhiteSpace(value:=deviceFamilyAndModel.Model) Then
            Throw New InvalidDataException(message:="The report's device information is missing.")
        End If
        record.DeviceModel = deviceFamilyAndModel.Model
        record.DeviceFamily = deviceFamilyAndModel.Family

        If pageText.Contains(value:="MiniMed Flex", ComparisonType) Then
            ValidateFlexSections(pageText)
            ParseFlex(record, pageText)
        Else
            Dim tables As Dictionary(Of String, StringTable) = ExtractPdfPigLegacyTables(filePath:=pdfFilePath)
            ParseLegacyTables(record, tables, pageText, strictErrors:=True)
        End If
        If Not record.IsValid OrElse String.IsNullOrWhiteSpace(value:=record.UserName) Then
            Throw New InvalidDataException(message:="The settings report is incomplete or invalid.")
        End If
    End Sub

    Friend Sub SetIsValid(record As PdfSettingsRecord, value As Boolean)
        Const bindingAttr As BindingFlags = BindingFlags.NonPublic Or BindingFlags.Instance
        Dim f As FieldInfo = record.GetType().GetField(name:="_isValid", bindingAttr)
        If f IsNot Nothing Then f.SetValue(obj:=record, value)
    End Sub

    Friend Sub ValidateFlexSections(pageText As String)
        Dim requiredSections As String() =
            {"Basal pattern settings",
             "Active insulin time",
             "Max bolus",
             "Carb ratio (g/U)",
             "Insulin sensitivity",
             "Blood Glucose Target Range",
             "Glucose settings - lows",
             "Glucose settings - highs",
             "Alert volume and mute"}

        For Each required As String In requiredSections
            If Not pageText.Contains(value:=required, ComparisonType) Then
                Throw New InvalidDataException(message:=$"The Flex report is missing {required}.")
            End If
        Next
    End Sub

End Module
