' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Drawing
Imports CareLink
Imports FluentAssertions
Imports Xunit

<Collection("Sequential")>
Public Class SystemVariablesTests

    <Fact>
    Public Sub GetTirHighLimit_ReturnsCorrectValue_ForUnits()
        NativeMmolL = True
        Dim highLimitMmol As Single = GetTirHighLimit()
        highLimitMmol.Should().Be(expected:=TirHighMmol10)
        NativeMmolL = False
        Dim highLimitMgdl As Single = GetTirHighLimit()
        highLimitMgdl.Should().Be(expected:=TirHighMmDl180)
        Dim convertedHighLimit As Single = highLimitMmol * 18.0F
        convertedHighLimit.Should().BeApproximately(expectedValue:=highLimitMgdl,
                                                    precision:=0.01F)
        RestoreDefaults()
    End Sub

    <Fact>
    Public Sub GetTirHighLimitWithUnits_UsesDecimalSeparator()
        NativeMmolL = True
        Dim expected As String = "10 Mmol/l"
        GetTirHighLimitWithUnits().Should().Be(expected)
        RestoreDefaults()
    End Sub

    <Fact>
    Public Sub GetTirLowLimit_ReturnsCorrectValue_ForUnits()
        NativeMmolL = True
        Dim lowLimitMmol As Single = GetTirLowLimit()
        lowLimitMmol.Should().Be(expected:=TirLowMmDl3_89)
        NativeMmolL = False
        Dim lowLimitMgdl As Single = GetTirLowLimit()
        lowLimitMgdl.Should().Be(expected:=TirLowMmol70)
        Dim convertedLowLimit As Single = lowLimitMmol * 18.0F
        convertedLowLimit.Should().BeApproximately(expectedValue:=lowLimitMgdl,
                                                   precision:=0.5F)
        RestoreDefaults()
    End Sub

    <Fact>
    Public Sub GetTirLowLimitWithUnits_UsesDecimalSeparator()
        NativeMmolL = True
        DecimalSeparator = ","
        Dim expected As String = "3,89 Mmol/l"
        GetTirLowLimitWithUnits().Should().Be(expected)
        RestoreDefaults()
    End Sub

    <Fact>
    Public Sub UpdateTirComplianceLabel_HandlesUnavailableAndCategories()
        Using label As New System.Windows.Forms.Label()
            UpdateTirComplianceLabel(label, direction:="High", deviations:=0, count:=0)
            label.Text.Should().Be(expected:=$"High{vbCrLf}N/A{Superscript2}")
            label.ForeColor.Should().Be(expected:=SystemColors.ControlText)

            UpdateTirComplianceLabel(label, direction:="Low", deviations:=8, count:=2)
            label.Text.Should().Be(expected:=$"Low{vbCrLf}Excellent{Superscript2}")
            label.ForeColor.Should().Be(expected:=Color.LimeGreen)

            UpdateTirComplianceLabel(label, direction:="High", deviations:=32, count:=2)
            label.Text.Should().Be(expected:=$"High{vbCrLf}(4) OK{Superscript2}")
            label.ForeColor.Should().Be(expected:=Color.Yellow)

            UpdateTirComplianceLabel(label, direction:="Low", deviations:=50, count:=2)
            label.Text.Should().Be(expected:=$"Low{vbCrLf}(5) Needs{vbCrLf}Improvement{Superscript2}")
            label.ForeColor.Should().Be(expected:=Color.Red)
        End Using
    End Sub

End Class
