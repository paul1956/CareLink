' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Public Module DeviceModelMap

    Private s_isFlexFit As Boolean? = Nothing

#Region "SKU to Device Mappings"

    Private ReadOnly s_series700Keys As String() = {"BLE700", "BLE720", "BLE740", "BLE770"}

    Private ReadOnly s_simpleraKeys As String() = {"SIMPLERA", "SIMPLERACC", "SIMPLERACCOLID"}

    Public ReadOnly s_instinctNames As New Dictionary(Of String, String)(StringComparer.OrdinalIgnoreCase) From {
        {"78893-01", "Instinct"},
        {"78953-01", "Instinct"},
        {"78954-01", "Instinct"},
        {"78955-01", "Instinct"},
        {"78956-01", "Instinct"},
        {"78957-01", "Instinct"},
        {"78958-01", "Instinct"},
        {"78959-01", "Instinct"},
        {"78960-01", "Instinct"},
        {"78963-01", "Instinct"},
        {"78964-01", "Instinct"},
        {"78965-01", "Instinct"},
        {"78968-01", "Instinct"},
        {"SKU-78893-01", "Instinct"},
        {"SKU-78953-01", "Instinct"},
        {"SKU-78954-01", "Instinct"},
        {"SKU-78955-01", "Instinct"},
        {"SKU-78956-01", "Instinct"},
        {"SKU-78957-01", "Instinct"},
        {"SKU-78958-01", "Instinct"},
        {"SKU-78959-01", "Instinct"},
        {"SKU-78960-01", "Instinct"},
        {"SKU-78963-01", "Instinct"},
        {"SKU-78964-01", "Instinct"},
        {"SKU-78965-01", "Instinct"},
        {"SKU-78968-01", "Instinct"},
        {"SKU-N/A", "Instinct"},
        {"NA", "Instinct"},
        {"N/A", "Instinct"},
        {"SKU-", "Instinct"}
    }

    Public ReadOnly s_models As New Dictionary(Of String, List(Of String))(Comparer) From {
            {"GM", New List(Of String) From {"GM"}},
        {"BLE700", New List(Of String) From {"MMT-1805", "MMT-1801", "MMT-1800"}},
        {"BLE720", New List(Of String) From {"MMT-1818", "MMT-1817", "MMT-1810", "MMT-1809"}},
        {"BLE740", New List(Of String) From {"MMT-1812", "MMT-1811"}},
        {"BLE770", New List(Of String) From {"MMT-1883", "MMT-1882", "MMT-1881", "MMT-1880"}},
        {"BLE780", New List(Of String) From {
            "MMT-1884", "MMT-1885", "MMT-1884XCU", "MMT-1885XCE", "MMT-1886", "MMT-1886XCE",
            "MMT-1884XCF", "MMT-1885XCF", "MMT-1886XCF", "MMT-1884XCY", "MMT-1885XCY",
            "MMT-1886XCY"
        }},
        {"GST", New List(Of String) From {"MMT-7811"}}, ' Guardian Sensor Transmitter
        {"SIMPLERA", New List(Of String) From {
            "MMT-5100", "MMT-5100", "MMT-5100K", "MMT-5100J", "MMT-5120", "MMT-5120",
            "MMT-5100CLX", "MMT-5100CLX", "MMT-5100CLX2", "MMT-5100CLX2", "MMT-5100CLXAL1",
            "MMT-5100CLXAL14", "MMT-5100CLXAL14M", "MMT-5100CLX2AL1", "MMT-5100CLX2AL14",
            "MMT-5100CLXP", "MMT-5100CLXP", "MMT-5100CLXPAL1", "MMT-5100CLXPAL14",
            "MMT-5100JLXAL1", "MMT-5100JLXAL14", "MMT-5100JLXAL14M", "MMT-5100JLX2AL1",
            "MMT-5100JLX2AL14", "MMT-5100JLXPAL1", "MMT-5100JLXPAL14"
        }},
        {"SIMPLERACC", New List(Of String) From {
            "MMT-8600", "MMT-8601", "MMT5100", "MMT-5100JC1", "MMT-5101W1",
            "MMT-5100JC2", "MMT-5101W2", "MMT-5100J", "MMT-5100JC4",
            "MMT-5100JD4", "MMT-5101W4", "MMT-5101P", "MMT-5101M"}},
        {"SIMPLERACCOLID", New List(Of String) From {"MMT-8602"}},
        {"NMX7", New List(Of String) From {"MMT-1906", "MMT-1907", "MMT-1908", "MMT-1909"}},
        {"CC840", New List(Of String) From {"MMT-8022", "MMT-8023", "MMT-8021"}},
        {"CC880", New List(Of String) From {
            "MMT-8062", "MMT-8063", "MMT-8082", "MMT-8083", "MMT-8084", "MMT-8085",
            "MMT-8162XCF", "MMT-8172XCF", "MMT-8163XCF",
            "MMT-8173XCF", "MMT-8173XCC"}},
        {"NMX8", New List(Of String) From {"MMT-8162", "MMT-8163"}},
        {"INSTINCT", New List(Of String) From {
            "SKU-78893-01", "SKU-78953-01", "SKU-78954-01", "SKU-78955-01",
            "SKU-78956-01", "SKU-78957-01", "SKU-78958-01", "SKU-78959-01",
            "SKU-78960-01", "SKU-78963-01", "SKU-78964-01", "SKU-78965-01",
            "SKU-78968-01", "78893-01", "78953-01", "78954-01", "78955-01",
            "78956-01", "78957-01", "78958-01", "78959-01", "78960-01",
            "78963-01", "78964-01", "78965-01", "78968-01", "SKU-N/A", "NA", "N/A", "SKU-"}},
        {"EAGLE", New List(Of String) From {"MMT-9015", "MMT-9017", "MMT-9115", "MMT-9117"}}
    }

    Public ReadOnly s_pumpNames As New Dictionary(Of String, String)(StringComparer.OrdinalIgnoreCase) From {
        {"GM", "Unknown"},
        {"MMT-1800", "Unknown"},
        {"MMT-1801", "MiniMed 700G Insulin Pump"},
        {"MMT-1805", "MiniMed 700G Insulin Pump"},
        {"MMT-1809", "MiniMed 720G Insulin Pump"},
        {"MMT-1810", "MiniMed 720G Insulin Pump"},
        {"MMT-1811", "MiniMed 740G Insulin Pump"},
        {"MMT-1812", "MiniMed™ 740G--mg/dL"},
        {"MMT-1817", "MiniMed 720G Insulin Pump"},
        {"MMT-1818", "MiniMed 720G Insulin Pump"},
        {"MMT-1880", "MiniMed™ 770G"},
        {"MMT-1881", "MiniMed™ 770G"},
        {"MMT-1882", "MiniMed™ 770G"},
        {"MMT-1883", "MiniMed™ 770G"},
        {"MMT-1884", "MiniMed™ 780G-US Update"},
        {"MMT-1884XCF", "MiniMed™ 780G Update"},
        {"MMT-1884XCU", "MiniMed™ 780G Update"},
        {"MMT-1884XCY", "MiniMed™ 780G Update"},
        {"MMT-1885", "MiniMed™ 780G-mmol/L"},
        {"MMT-1885XCE", "MiniMed™ 780G-mmol/L"},
        {"MMT-1885XCF", "MiniMed™ 780G-mmol/L"},
        {"MMT-1885XCY", "MiniMed™ 780G"},
        {"MMT-1886", "MiniMed™ 780G Update"},
        {"MMT-1886XCE", "MiniMed™ 780G Update"},
        {"MMT-1886XCF", "MiniMed™ 780G Update"},
        {"MMT-1886XCY", "MiniMed™ 780G Update"},
        {"MMT-1906", "MiniMed™ Flex"},
        {"MMT-1907", "MiniMed™ Flex"},
        {"MMT-1908", "MiniMed™ Flex"},
        {"MMT-1909", "MiniMed™ Flex"},
        {"MMT-8021", "MiniMed™ Fit"},
        {"MMT-8022", "MiniMed™ Fit"},
        {"MMT-8023", "MiniMed™ Fit"},
        {"MMT-8062", "MiniMed™ Flex-mg/dL"},
        {"MMT-8063", "MiniMed™ Flex"},
        {"MMT-8082", "MiniMed™ Flex"},
        {"MMT-8083", "MiniMed™ Flex"},
        {"MMT-8084", "MiniMed™ Flex"},
        {"MMT-8085", "MiniMed™ Flex"},
        {"MMT-8162", "MiniMed™ Flex2-mg/dL"},
        {"MMT-8162XCF", "MiniMed™ Flex2-mg/dL"},
        {"MMT-8163", "MiniMed™ Flex2"},
        {"MMT-8163XCF", "MiniMed™ Flex2"},
        {"MMT-8172XCF", "MiniMed™ Flex2"},
        {"MMT-8173XCC", "MiniMed™ Flex2"},
        {"MMT-8173XCF", "MiniMed™ Flex2"},
        {"MMT-9015", "MiniMed™ Fit"},
        {"MMT-9017", "MiniMed™ Fit"},
        {"MMT-9115", "MiniMed™ Fit"},
        {"MMT-9117", "MiniMed™ Fit"}
    }

    Public ReadOnly s_simpleraNames As New Dictionary(Of String, String)(StringComparer.OrdinalIgnoreCase) From {
        {"MMT5100", "Simplera Sync"},
        {"MMT-5100", "Simplera Sync"},
        {"MMT-5100CLX", "Simplera Sync"},
        {"MMT-5100CLX2", "Simplera Sync"},
        {"MMT-5100CLX2AL1", "Simplera Sync"},
        {"MMT-5100CLX2AL14", "Simplera Sync"},
        {"MMT-5100CLXAL1", "Simplera Sync"},
        {"MMT-5100CLXAL14", "Simplera Sync"},
        {"MMT-5100CLXAL14M", "Simplera Sync"},
        {"MMT-5100CLXP", "Simplera Sync"},
        {"MMT-5100CLXPAL1", "Simplera Sync"},
        {"MMT-5100CLXPAL14", "Simplera Sync"},
        {"MMT-5100J", "Simplera Sync"},
        {"MMT-5100JC1", "Simplera Sync"},
        {"MMT-5100JC2", "Simplera Sync"},
        {"MMT-5100JC4", "Simplera Sync"},
        {"MMT-5100JD4", "Simplera Sync"},
        {"MMT-5100JLX2AL1", "Simplera Sync"},
        {"MMT-5100JLX2AL14", "Simplera Sync"},
        {"MMT-5100JLXAL1", "Simplera Sync"},
        {"MMT-5100JLXAL14", "Simplera Sync"},
        {"MMT-5100JLXAL14M", "Simplera Sync"},
        {"MMT-5100JLXPAL1", "Simplera Sync"},
        {"MMT-5100JLXPAL14", "Simplera Sync"},
        {"MMT-5100K", "Simplera Sync"},
        {"MMT-5101M", "Simplera Sync"},
        {"MMT-5101P", "Simplera Sync"},
        {"MMT-5101W1", "Simplera Sync"},
        {"MMT-5101W2", "Simplera Sync"},
        {"MMT-5101W4", "Simplera Sync"},
        {"MMT-5120", "Simplera Sync"},
        {"MMT-8600", "Simplera"},
        {"MMT-8601", "Simplera"},
        {"MMT-8602", "Simplera"}
    }

#End Region

    ''' <summary>
    '''  Checks if the SKU is in any of the specified groups.
    ''' </summary>
    ''' <param name="sku">The SKU to check.</param>
    ''' <param name="keys">The groups to check against.</param>
    ''' <returns>
    '''  <see langword="True"/> if the SKU is in any of the specified groups;
    '''  otherwise, <see langword="False"/>.
    ''' </returns>
    Private Function IsInGroups(sku As String, keys As String()) As Boolean
        If String.IsNullOrWhiteSpace(value:=sku) Then
            Return False
        End If
        Dim value As String = sku.Trim
        For Each key As String In keys
            Dim list As List(Of String) = Nothing
            If s_models.TryGetValue(key, value:=list) AndAlso
               list.Contains(value, Comparer) Then
                Return True
            End If
        Next
        Return False
    End Function

    ' Returns the first group containing the SKU, or Nothing if not found
    Public Function FindGroup(sku As String) As String
        For Each kvp As KeyValuePair(Of String, List(Of String)) In s_models
            If kvp.Value.Contains(value:=sku, Comparer) Then
                Return kvp.Key
            End If
        Next
        Return Nothing
    End Function

    ''' <summary>
    '''  Gets the display name of a pump model based on its model number.
    ''' </summary>
    ''' <param name="modelNumber">The model number of the pump.</param>
    ''' <returns>
    '''  The display name of the pump if recognized;
    '''  otherwise, "Unknown".
    ''' </returns>
    Public Function GetPumpFriendlyName() As String
        If PatientData Is Nothing Then
            Return "Unknown"
        End If

        Dim pumpFriendlyName As String = Nothing
        Return If(s_pumpNames.TryGetValue(key:=PatientData.MedicalDeviceInformation.ModelNumber, value:=pumpFriendlyName),
                  pumpFriendlyName,
                  "Unknown")
    End Function

    ''' <summary>
    '''  Gets the SKUs for the specified group.
    ''' </summary>
    ''' <param name="group">The group name.</param>
    ''' <returns>
    '''  A list of SKUs for the specified group if found;
    '''  otherwise, an empty list.
    ''' </returns>
    Public Function GetSkus(group As String) As List(Of String)
        Dim result As List(Of String) = Nothing
        Return If(s_models.TryGetValue(key:=group, value:=result),
                  result,
                  New List(Of String)())
    End Function

    ''' <summary>
    '''  Checks if the <see cref="PatientData.MedicalDeviceInformation.ModelNumber"/>
    '''  is a 700 series model.
    ''' </summary>
    ''' <returns>
    '''  <see langword="True"/> if the model number is a 700 series model;
    '''  otherwise, <see langword="False"/>.
    ''' </returns>
    Public Function Is700Series() As Boolean
        If IsPatientDataEmpty() Then Return False
        Return IsInGroups(sku:=PatientData.MedicalDeviceInformation.ModelNumber,
                          keys:=s_series700Keys)
    End Function

    ''' <summary>
    '''  Gets a value indicating whether the current pump model is a Flex model.
    ''' </summary>
    ''' <returns>
    '''  <see langword="True"/> if the current pump model is a Flex model;
    '''  otherwise, <see langword="False"/>.
    ''' </returns>
    Public Function IsFlexFit() As Boolean
        If s_isFlexFit.HasValue Then
            Return s_isFlexFit.Value
        End If
        If PatientData Is Nothing Then
            Return False
        End If
        Dim pumpName As String = GetPumpFriendlyName()
        s_isFlexFit = pumpName.ContainsNoCase(value:="Flex") OrElse
            pumpName.ContainsNoCase(value:="Fit")
        Return s_isFlexFit.Value
    End Function

    ''' <summary>
    '''  Clears the cached Flex model result so it can be recalculated.
    ''' </summary>
    Public Sub IsFlexFitReset()
        s_isFlexFit = Nothing
    End Sub

    Public Function IsSimplera(sensorProductModel As String) As Boolean
        Return IsInGroups(sku:=sensorProductModel, keys:=s_simpleraKeys)
    End Function

End Module
