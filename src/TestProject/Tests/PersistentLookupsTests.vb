' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Globalization
Imports System.IO
Imports CareLink
Imports FluentAssertions
Imports Xunit

<Collection("Sequential")>
Public Class PersistentLookupsTests
    Implements IDisposable

    Private ReadOnly _folder As String =
        Path.Combine(Path.GetTempPath(), $"CareLinkLookups-{Guid.NewGuid()}")

    Private Function CreateLookups() As PersistentLookups
        Return New PersistentLookups(folder:=_folder)
    End Function

    <Fact>
    Public Sub BuiltInLookups_InitializeTemplatesAndPlaceholders()
        Dim lookups As PersistentLookups = Me.CreateLookups()
        Dim legacy As PersistentLookups.NotificationTemplate =
            lookups.ErrorLookup(faultId:="51")
        Dim flex As PersistentLookups.NotificationTemplate =
            lookups.ErrorLookup(faultId:="2.5")

        Assert.Contains(expected:="deliveredAmount",
                        collection:=legacy.Placeholders)
        Assert.Contains(expected:="unitsRemaining",
                        collection:=flex.Placeholders)
    End Sub

    <Fact>
    Public Sub BuiltInLookups_PreferCuratedMessagesAndNormalizeFlexKeys()
        Dim lookups As PersistentLookups = Me.CreateLookups()
        Dim savedCulture As CultureInfo = CultureInfo.CurrentCulture
        Try
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(name:="fr-FR")
            Assert.Contains(expectedSubstring:="Urgent low sensor glucose",
                            actualString:=lookups.ErrorLookup(faultId:="1.0").Message)
            Assert.Contains(expectedSubstring:="Urgent low sensor glucose",
                            actualString:=lookups.ErrorLookup(faultId:="1.000").Message)
            Assert.NotNull([object]:=lookups.ErrorLookup(faultId:="1.0500"))
            Assert.Contains(expectedSubstring:="Pump Error",
                            actualString:=lookups.ErrorLookup(faultId:="2").Message)
            Assert.Contains(expectedSubstring:="Reservoir Low",
                            actualString:=lookups.ErrorLookup(faultId:="2.5").Message)
        Finally
            CultureInfo.CurrentCulture = savedCulture
        End Try
    End Sub

    Public Sub Dispose() Implements IDisposable.Dispose
        If Directory.Exists(path:=_folder) Then
            Directory.Delete(path:=_folder, recursive:=True)
        End If
        GC.SuppressFinalize(obj:=Me)
    End Sub

    <Fact>
    Public Sub Render_UsesCurrentValuesAndKeepsMissingPlaceholders()
        Dim lookups As PersistentLookups = Me.CreateLookups()
        Dim message As String = Nothing
        Dim data As New Dictionary(Of String, String)(Comparer) From {
            {"AdditionalInfo", "{""deliveredAmount"":""1.2""}"}}

        Assert.True(condition:=TranslateNotificationMessageId(jsonDictionary:=data,
                                                              faultId:="51",
                                                              message,
                                                              lookups))
        Assert.Contains(expectedSubstring:="1.2 of (programmedAmount) U delivered",
                        actualString:=message)
        Assert.Contains(expectedSubstring:="(notDeliveredAmount) U not delivered",
                        actualString:=message)
        data(key:="AdditionalInfo") =
            "{""deliveredAmount"":""2.4"",""programmedAmount"":""5.0"",""notDeliveredAmount"":""2.6""}"
        Assert.True(condition:=TranslateNotificationMessageId(jsonDictionary:=data,
                                                              faultId:="51",
                                                              message,
                                                              lookups))
        Assert.Contains(expectedSubstring:="2.4 of 5.0 U delivered",
                        actualString:=message)
        Assert.Contains(expectedSubstring:="2.6 U not delivered",
                        actualString:=message)
        data.Remove(key:="AdditionalInfo")
        data.Add(key:="AdditionalInfo:deliveredAmount",
                 value:="3.0")
        data.Add(key:="AdditionalInfo:programmedAmount",
                 value:="5.0")
        data.Add(key:="AdditionalInfo:notDeliveredAmount",
                 value:="2.0")
        Assert.True(condition:=TranslateNotificationMessageId(jsonDictionary:=data,
                                                              faultId:="51",
                                                              message,
                                                              lookups))
        Assert.Contains(expectedSubstring:="3.0 of 5.0 U delivered",
                        actualString:=message)
        Assert.Contains(expectedSubstring:="2.0 U not delivered",
                        actualString:=message)
    End Sub

    <Fact>
    Public Sub Translate_UnknownAndNonnumericIds_ReturnFalse()
        Dim lookups As PersistentLookups = Me.CreateLookups()
        Dim data As New Dictionary(Of String, String)()
        Dim message As String = String.Empty

        Assert.False(condition:=TranslateNotificationMessageId(jsonDictionary:=data,
                                                               faultId:="9000",
                                                               message,
                                                               lookups))
        Assert.False(condition:=TranslateNotificationMessageId(jsonDictionary:=data,
                                                               faultId:="BC_SID_MAX_FILL_DROPS_QUESITION",
                                                               message,
                                                               lookups))
        Assert.Equal(expected:=String.Empty,
                     actual:=message)
    End Sub

    <Theory>
    <InlineData("MGDL", "64 mg/dL", "mg/dL")>
    <InlineData("MMOLL", "3.5 mmol/L", "Mmol/l")>
    Public Sub Translate_UsesCurrentPatientUnitsForGlucosePlaceholders(units As String,
                                                                       expectedLow As String,
                                                                       expectedUnits As String)
        Dim previousPatient As PatientDataInfo = PatientData
        Try
            PatientData = New PatientDataInfo With {.BgUnits = units}
            Dim lookups As PersistentLookups = Me.CreateLookups()
            Dim data As New Dictionary(Of String, String)(Comparer)
            Dim message As String = Nothing

            TranslateNotificationMessageId(jsonDictionary:=data,
                                           faultId:="1.0",
                                           message,
                                           lookups).Should().BeTrue()
            message.Should().Contain(expected:=expectedLow)
            TranslateNotificationMessageId(jsonDictionary:=data,
                                           faultId:="787",
                                           message,
                                           lookups).Should().BeTrue()
            message.Should().Contain(expected:=expectedUnits)
        Finally
            PatientData = previousPatient
        End Try
    End Sub

    <Fact>
    Public Sub UnknownFault_ReturnsNothing()
        Dim lookups As PersistentLookups = Me.CreateLookups()
        Assert.Null([object]:=lookups.ErrorLookup(faultId:="9000"))
    End Sub

    <Fact>
    Public Sub UnrepresentableFlexId_IsRejectedRatherThanRounded()
        Dim lookups As PersistentLookups = Me.CreateLookups()
        Dim testCode As Func(Of Object) =
                Function()
                    Return lookups.ErrorLookup(faultId:="1.00000000000000000000000000001")
                End Function
        Assert.Throws(Of FormatException)(testCode)
    End Sub

End Class
