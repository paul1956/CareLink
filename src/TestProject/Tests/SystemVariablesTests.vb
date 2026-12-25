' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Drawing
Imports System.Runtime.ExceptionServices
Imports System.Threading
Imports System.Windows.Forms
Imports CareLink
Imports FluentAssertions
Imports Xunit

<Collection("Sequential")>
Public Class SystemVariablesTests
    Implements IDisposable

    Private ReadOnly _units As New TestNativeUnitsScope()

    <Theory>
    <InlineData(True, "HighLimitMgdL", "HighLimit", 190.0F, True)>
    <InlineData(True, "HighLimitMgdL", "HighLimit", 170.0F, False)>
    <InlineData(False, "HighLimitMgdL", "HighLimit", 190.0F, True)>
    <InlineData(False, "HighLimitMgdL", "HighLimit", 170.0F, False)>
    <InlineData(True, "LowLimitMgdL", "LowLimit", 60.0F, True)>
    <InlineData(True, "LowLimitMgdL", "LowLimit", 80.0F, False)>
    <InlineData(False, "LowLimitMgdL", "LowLimit", 60.0F, True)>
    <InlineData(False, "LowLimitMgdL", "LowLimit", 80.0F, False)>
    <InlineData(True, "HighLimitMmolL", "HighLimit", 11.0F, True)>
    <InlineData(True, "HighLimitMmolL", "HighLimit", 9.0F, False)>
    <InlineData(False, "HighLimitMmolL", "HighLimit", 11.0F, True)>
    <InlineData(False, "HighLimitMmolL", "HighLimit", 9.0F, False)>
    <InlineData(True, "LowLimitMmolL", "LowLimit", 3.0F, True)>
    <InlineData(True, "LowLimitMmolL", "LowLimit", 4.5F, False)>
    <InlineData(False, "LowLimitMmolL", "LowLimit", 3.0F, True)>
    <InlineData(False, "LowLimitMmolL", "LowLimit", 4.5F, False)>
    Public Sub CellFormattingSg_UsesTheColumnUnits(nativeUnits As Boolean,
                                                    columnName As String,
                                                    partialKey As String,
                                                    sensorValue As Single,
                                                    highlighted As Boolean)
        Dim failure As Exception = Nothing
        Dim start As ThreadStart =
            Sub()
                Try
                    TestNativeUnitsScope.SetUnits(asMmolL:=nativeUnits)
                    Using grid As New DataGridView(), font As New Font("Segoe UI", 9.0F)
                        grid.Columns.Add(columnName, headerText:=columnName)
                        grid.Rows.Add()
                        Dim style As New DataGridViewCellStyle With {
                            .BackColor = Color.Black, .ForeColor = Color.White, .Font = font}
                        Dim e As New DataGridViewCellFormattingEventArgs(columnIndex:=0, rowIndex:=0,
                                                                        value:=sensorValue,
                                                                        desiredType:=GetType(String), cellStyle:=style)
                        Try
                            grid.CellFormattingSg(e, partialKey)
                            Dim expected As Color = If(highlighted,
                                                       If(partialKey = NameOf(Limit.HighLimit),
                                                          Color.Yellow, Color.FromArgb(red:=255, green:=160, blue:=160)),
                                                       Color.White)
                            e.CellStyle.ForeColor.ToArgb().Should().Be(expected:=expected.ToArgb())
                        Finally
                            If e.CellStyle.Font IsNot font Then
                                e.CellStyle.Font.Dispose()
                            End If
                        End Try
                    End Using
                Catch ex As Exception
                    failure = ex
                End Try
            End Sub

        Dim thread As New Thread(start)
        thread.SetApartmentState(state:=ApartmentState.STA)
        thread.Start()
        thread.Join()
        If failure IsNot Nothing Then
            ExceptionDispatchInfo.Capture(source:=failure).Throw()
        End If
    End Sub

    Public Sub Dispose() Implements IDisposable.Dispose
        GC.SuppressFinalize(obj:=Me)
        _units.Dispose()
    End Sub

    <Fact>
    Public Sub GetTirHighLimit_ReturnsCorrectValue_ForUnits()
        TestNativeUnitsScope.SetUnits(asMmolL:=True)
        Dim highLimitMmol As Single = GetTirHighLimit()
        highLimitMmol.Should().Be(expected:=TirHighMmol10)
        TestNativeUnitsScope.SetUnits(asMmolL:=False)
        Dim highLimitMgdl As Single = GetTirHighLimit()
        highLimitMgdl.Should().Be(expected:=TirHighMmDl180)
        Dim convertedHighLimit As Single = highLimitMmol * MmolLUnitsDivisor
        convertedHighLimit.Should().BeApproximately(expectedValue:=highLimitMgdl,
                                                    precision:=0.01F)
        RestoreDefaults()
    End Sub

    <Fact>
    Public Sub GetTirHighLimitWithUnits_UsesDecimalSeparator()
        TestNativeUnitsScope.SetUnits(asMmolL:=True)
        Dim expected As String = "10 Mmol/l"
        GetTirHighLimitWithUnits().Should().Be(expected)
        RestoreDefaults()
    End Sub

    <Fact>
    Public Sub GetTirLowLimit_ReturnsCorrectValue_ForUnits()
        TestNativeUnitsScope.SetUnits(asMmolL:=True)
        Dim lowLimitMmol As Single = GetTirLowLimit()
        lowLimitMmol.Should().Be(expected:=TirLowMmDl3_89)
        TestNativeUnitsScope.SetUnits(asMmolL:=False)
        Dim lowLimitMgdl As Single = GetTirLowLimit()
        lowLimitMgdl.Should().Be(expected:=TirLowMmol70)
        Dim convertedLowLimit As Single = lowLimitMmol * MmolLUnitsDivisor
        convertedLowLimit.Should().BeApproximately(expectedValue:=lowLimitMgdl,
                                                   precision:=0.5F)
        RestoreDefaults()
    End Sub

    <Fact>
    Public Sub GetTirLowLimitWithUnits_UsesDecimalSeparator()
        TestNativeUnitsScope.SetUnits(asMmolL:=True)
        DecimalSeparator = ","
        Dim expected As String = "3,89 Mmol/l"
        GetTirLowLimitWithUnits().Should().Be(expected)
        RestoreDefaults()
    End Sub

    <Fact>
    Public Sub TirCompliance_ExcludesOppositeSideAndHandlesNoReadings()
        Dim empty As TirCompliance =
            CalculateTirCompliance(readings:=Array.Empty(Of SG)())
        empty.TotalCount.Should().Be(expected:=0)

        Dim highOnly As SG() = {New SG With {.Sg = 300.0F}}
        Dim compliance As TirCompliance =
            CalculateTirCompliance(readings:=highOnly)
        compliance.LowCount.Should().Be(expected:=0)
        compliance.HighCount.Should().Be(expected:=1)
        compliance.HighDeviations.Should().Be(expected:=14400)
    End Sub

    <Theory>
    <InlineData(False)>
    <InlineData(True)>
    Public Sub TirCompliance_SeparatesLowAndHighReadings(nativeUnits As Boolean)
        TestNativeUnitsScope.SetUnits(asMmolL:=nativeUnits)
        Dim readings As SG() = {
            New SG With {.Sg = 69.0F},
            New SG With {.Sg = 70.0F},
            New SG With {.Sg = 180.0F},
            New SG With {.Sg = 300.0F},
            New SG With {.Sg = 0.0F}}

        Dim compliance As TirCompliance =
            CalculateTirCompliance(readings)

        compliance.TotalCount.Should().Be(expected:=4)
        compliance.LowCount.Should().Be(expected:=3)
        compliance.LowDeviations.Should().Be(expected:=1)
        compliance.HighCount.Should().Be(expected:=3)
        compliance.HighDeviations.Should().Be(expected:=14400)
    End Sub

    <Theory>
    <InlineData(False, 181.0F, "Excellent")>
    <InlineData(True, 181.0F, "Excellent")>
    <InlineData(False, 300.0F, "Needs")>
    <InlineData(True, 300.0F, "Needs")>
    Public Sub TirCompliance_UsesMgdLForHighReadings(nativeUnits As Boolean, value As Single, category As String)
        TestNativeUnitsScope.SetUnits(asMmolL:=nativeUnits)
        Dim readings As New List(Of SG)
        For index As Integer = 1 To 287
            readings.Add(item:=New SG With {.Sg = 120.0F})
        Next
        readings.Add(item:=New SG With {.Sg = value})

        Dim compliance As TirCompliance =
            CalculateTirCompliance(readings)
        Using label As New Label()
            UpdateTirComplianceLabel(label,
                                     direction:="High",
                                     deviations:=compliance.HighDeviations,
                                     count:=compliance.HighCount)
            label.Text.Should().Contain(expected:=category)
        End Using
    End Sub

    <Theory>
    <InlineData(True)>
    <InlineData(False)>
    Public Sub TirLimits_UseNativeUnitsOnlyWhenUnitIsOmitted(nativeUnits As Boolean)
        TestNativeUnitsScope.SetUnits(asMmolL:=nativeUnits)
        GetTirHighLimit().Should().Be(expected:=If(nativeUnits, 10.0F, 180.0F))
        GetTirLowLimit().Should().Be(expected:=If(nativeUnits, 3.89F, 70.0F))
        GetTirHighLimit(asMmolL:=Nothing).Should().Be(expected:=If(nativeUnits, 10.0F, 180.0F))
        GetTirLowLimit(asMmolL:=Nothing).Should().Be(expected:=If(nativeUnits, 3.89F, 70.0F))
        GetTirHighLimit(asMmolL:=True).Should().Be(expected:=10.0F)
        GetTirLowLimit(asMmolL:=True).Should().Be(expected:=3.89F)
        GetTirHighLimit(asMmolL:=False).Should().Be(expected:=180.0F)
        GetTirLowLimit(asMmolL:=False).Should().Be(expected:=70.0F)
    End Sub

    <Fact>
    Public Sub UpdateTirComplianceLabel_HandlesUnavailableAndCategories()
        Using label As New Label()
            UpdateTirComplianceLabel(label,
                                     direction:="High",
                                     deviations:=0,
                                     count:=0)
            label.Text.Should().Be(expected:=$"High{vbCrLf}N/A{Superscript2}")
            label.ForeColor.Should().Be(expected:=SystemColors.ControlText)

            UpdateTirComplianceLabel(label,
                                     direction:="Low",
                                     deviations:=8,
                                     count:=2)
            label.Text.Should().Be(expected:=$"Low{vbCrLf}Excellent{Superscript2}")
            label.ForeColor.Should().Be(expected:=Color.LimeGreen)

            UpdateTirComplianceLabel(label,
                                     direction:="High",
                                     deviations:=32,
                                     count:=2)
            label.Text.Should().Be(expected:=$"High{vbCrLf}(4) OK{Superscript2}")
            label.ForeColor.Should().Be(expected:=Color.Yellow)

            UpdateTirComplianceLabel(label,
                                     direction:="Low",
                                     deviations:=50,
                                     count:=2)
            label.Text.Should().Be(expected:=$"Low{vbCrLf}(5) Needs{vbCrLf}Improvement{Superscript2}")
            label.ForeColor.Should().Be(expected:=Color.Red)
        End Using
    End Sub

End Class
