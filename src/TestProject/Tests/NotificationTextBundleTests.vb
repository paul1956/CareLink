' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Globalization
Imports System.IO
Imports System.Text
Imports CareLink
Imports FluentAssertions
Imports Xunit

Public Class NotificationTextBundleTests

    <Fact>
    Public Sub EmbeddedBundle_DistinguishesNumericKeyVariants()
        Using stream As Stream = GetType(PersistentLookups).Assembly.GetManifestResourceStream(
            name:="CareLink.ProgramJsonData.Text.json")
            stream.Should().NotBeNull()
            Dim bundle As NotificationTextBundle = NotificationTextBundle.Load(stream)
            Dim first As String = Nothing
            Dim second As String = Nothing
            Dim culture As CultureInfo = CultureInfo.GetCultureInfo(name:="en-US")

            bundle.TryGetMessage(resourceKey:="page.connect.sms.content.ble.780.alarm.775", culture,
                                 message:=first).Should().BeTrue()
            bundle.TryGetMessage(resourceKey:="page.connect.sms.content.ble.780.alarm.775.001", culture,
                                 message:=second).Should().BeTrue()

            first.Should().NotBeNullOrWhiteSpace()
            second.Should().NotBeNullOrWhiteSpace().And.NotBe(unexpected:=first)
        End Using
    End Sub

    <Fact>
    Public Sub Load_RejectsMalformedBundle()
        Using stream As New MemoryStream(buffer:=Encoding.UTF8.GetBytes(s:="[{""en_US"":[]} ]"))
            Dim act As Action = Sub() NotificationTextBundle.Load(stream)
            act.Should().Throw(Of InvalidDataException)()
        End Using
    End Sub

    <Fact>
    Public Sub Lookup_UsesExactKeyAndLanguageWithEnglishFallback()
        Const json As String = "[{""en_US"":{""alarm.7"":""English"",""alarm.7.001"":""Variant""}}," &
                               "{""fr_FR"":{""alarm.7"":""French""}}]"
        Using stream As New MemoryStream(buffer:=Encoding.UTF8.GetBytes(s:=json))
            Dim bundle As NotificationTextBundle = NotificationTextBundle.Load(stream)
            Dim message As String = Nothing
            Dim french As CultureInfo = CultureInfo.GetCultureInfo(name:="fr-FR")

            bundle.TryGetMessage(resourceKey:="alarm.7", culture:=french, message).Should().BeTrue()
            message.Should().Be(expected:="French")
            bundle.TryGetMessage(resourceKey:="alarm.7.001", culture:=french, message).Should().BeTrue()
            message.Should().Be(expected:="Variant")
            bundle.TryGetMessage(resourceKey:="alarm.7.01", culture:=french, message).Should().BeFalse()
            message.Should().BeNull()
        End Using
    End Sub

End Class
