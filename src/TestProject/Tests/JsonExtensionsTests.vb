' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Text.Json
Imports System.Text.Json.Nodes
Imports CareLink
Imports FluentAssertions
Imports Xunit

<Collection("Sequential")>
Public Class JsonExtensionsTests

    <Theory>
    <InlineData("""abc""", "abc")>
    <InlineData("true", "True")>
    <InlineData("false", "False")>
    <InlineData("12.5", "12.5")>
    <InlineData("null", "")>
    <InlineData("""""", "")>
    <InlineData("{}", "")>
    <InlineData("[]", "")>
    <InlineData("{""a"":1}", "{""a"":1}")>
    <InlineData("[1,2]", "[1,2]")>
    Public Sub ElementToString_ReturnsExpectedText(json As String, expected As String)
        ParseJsonElement(json).ElementToString().Should().Be(expected)
    End Sub

    <Fact>
    Public Sub FromJson_Element_Deserializes()
        Dim result As List(Of Integer) =
            ParseJsonElement(json:="[1,2,3]").FromJson(Of List(Of Integer))()

        result.Should().Equal(1, 2, 3)
    End Sub

    <Fact>
    Public Sub FromJson_String_DeserializesCaseInsensitiveAndNumericStrings()
        Dim result As Dictionary(Of String, Integer) =
            "{""a"":""5"",""B"":6}".FromJson(Of Dictionary(Of String, Integer))()

        result.Should().Contain(expected:=New KeyValuePair(Of String, Integer)(key:="a", value:=5))
        result.Should().Contain(expected:=New KeyValuePair(Of String, Integer)(key:="B", value:=6))
    End Sub

    <Fact>
    Public Sub IsEmpty_DefaultElement_IsTrue()
        Dim element As JsonElement = Nothing

        element.IsEmpty().Should().BeTrue()
    End Sub

    <Theory>
    <InlineData("null", True)>
    <InlineData("""""", True)>
    <InlineData("{}", True)>
    <InlineData("[]", True)>
    <InlineData("""x""", False)>
    <InlineData("0", False)>
    <InlineData("true", False)>
    <InlineData("false", False)>
    <InlineData("[1]", False)>
    <InlineData("{""a"":1}", False)>
    Public Sub IsEmpty_ReturnsExpectedValue(json As String, expected As Boolean)
        ParseJsonElement(json).IsEmpty().Should().Be(expected)
    End Sub

    <Fact>
    Public Sub IsValidJson_NullString_IsFalse()
        Dim value As String = Nothing

        value.IsValidJson().Should().BeFalse()
    End Sub

    <Theory>
    <InlineData("{""a"":1}", True)>
    <InlineData("[1,2,3]", True)>
    <InlineData("""text""", True)>
    <InlineData("true", True)>
    <InlineData("null", True)>
    <InlineData("-12.5e3", True)>
    <InlineData("42", True)>
    <InlineData("", False)>
    <InlineData("   ", False)>
    <InlineData("hello", False)>
    <InlineData("10/4/2026 7:26:20 AM", False)>
    <InlineData("12abc", False)>
    Public Sub IsValidJson_ReturnsExpectedValue(value As String, expected As Boolean)
        value.IsValidJson().Should().Be(expected)
    End Sub

    <Fact>
    Public Sub JsonElementToDictionary_NonObject_Throws()
        Dim element As JsonElement = ParseJsonElement(json:="[1]")

        Dim act As Func(Of Dictionary(Of String, JsonElement)) =
            Function()
                Return element.ElementToDictionary()
            End Function

        act.Should().Throw(Of ArgumentException)()
    End Sub

    <Fact>
    Public Sub JsonElementToDictionary_Object_ReturnsProperties()
        Dim dict As Dictionary(Of String, JsonElement) =
            ParseJsonElement(json:="{""a"":1,""b"":""x""}").ElementToDictionary()

        Dim expectation As String() = {"a", "b"}
        dict.Keys.Should().BeEquivalentTo(expectation)
        dict(key:="a").GetInt32().Should().Be(expected:=1)
        dict(key:="b").GetString().Should().Be(expected:="x")
    End Sub

    <Fact>
    Public Sub JsonToDictionary_BlankOrInvalid_ReturnsEmpty()
        Dim nothingJson As String = Nothing

        nothingJson.JsonToDictionary().Should().BeEmpty()
        Dim blank As String = "  "
        Dim invalid As String = "not json"

        blank.JsonToDictionary().Should().BeEmpty()
        invalid.JsonToDictionary().Should().BeEmpty()
    End Sub

    <Fact>
    Public Sub JsonToDictionary_ScalarsAndNestedObjects_AreFlattened()
        Dim json As String =
            "{""name"":""bob"",""count"":3,""flag"":true,""nested"":{""k"":""v""},""nothing"":null}"

        Dim dict As Dictionary(Of String, String) =
            json.JsonToDictionary()

        dict(key:="name").Should().Be(expected:="bob")
        dict(key:="count").Should().Be(expected:="3")
        dict(key:="flag").Should().Be(expected:="True")
        dict(key:="nested:k").Should().Be(expected:="v")
        dict(key:="nothing").Should().BeNull()
    End Sub

    <Fact>
    Public Sub JsonToListOfDictionary_BlankOrInvalid_ReturnsEmptyList()
        Dim nothingJson As String = Nothing

        JsonToListOfDictionary(json:=nothingJson).Should().BeEmpty()
        JsonToListOfDictionary(json:="bad").Should().BeEmpty()
    End Sub

    <Fact>
    Public Sub Parse_InvalidJson_Throws()
        Dim action As Action = Sub() ParseJsonElement(json:="{invalid}")

        action.Should().Throw(Of JsonException)()
    End Sub

    <Fact>
    Public Sub Parse_ReturnsIndependentJsonElement()
        Dim element As JsonElement = ParseJsonElement(json:="{""items"":[1,null]}")

        element.GetProperty(propertyName:="items")(index:=0).GetInt32().Should().Be(expected:=1)
        element.GetProperty(propertyName:="items")(index:=1).ValueKind.Should().Be(expected:=JsonValueKind.Null)
    End Sub

    <Fact>
    Public Sub PatientData_BundledSampleDeserializesWithAudit()
        Dim json As String = System.IO.File.ReadAllText(path:=FileIoHelpers.GetTestDataPath())
        Dim fields As New HashSet(Of String)(Comparer)

        Dim patient As PatientDataInfo =
            ParsePatientData(element:=ParseJsonElement(json),
                             unknownFields:=fields)

        patient.Should().NotBeNull()
        patient.Markers.Should().NotBeNullOrEmpty()
    End Sub

    <Fact>
    Public Sub PatientData_FailedLoadPreservesCurrentData()
        Dim previousPatient As PatientDataInfo = PatientData
        Dim previousElement As JsonElement = PatientDataElement
        Dim currentPatient As New PatientDataInfo With {.TimeFormat = "HR_12"}
        Dim currentElement As JsonElement = ParseJsonElement(json:="{""timeFormat"":""HR_12""}")
        Try
            PatientData = currentPatient
            PatientDataElement = currentElement
            Dim invalid As JsonElement = ParseJsonElement(json:="{""timeFormat"":42}")
            Dim action As Action = Sub() DeserializePatientElement(element:=invalid, auditFields:=False)

            action.Should().Throw(Of JsonException)()
            PatientData.Should().BeSameAs(expected:=currentPatient)
            PatientDataElement.GetRawText().Should().Be(expected:=currentElement.GetRawText())
        Finally
            PatientData = previousPatient
            PatientDataElement = previousElement
        End Try
    End Sub

    <Theory>
    <InlineData("null")>
    <InlineData("[]")>
    <InlineData("{}")>
    <InlineData("{""unrelated"":1}")>
    <InlineData("{""timeFormat"":42}")>
    Public Sub PatientData_InvalidContentThrows(json As String)
        Dim element As JsonElement = ParseJsonElement(json)
        Dim action As Action = Sub() ParsePatientData(element, unknownFields:=Nothing)

        action.Should().Throw(Of JsonException)()
    End Sub

    <Fact>
    Public Sub PatientData_RecognizesActiveNotificationGuidAndReportsOtherUnknownFields()
        Dim json As String = "{""notificationHistory"":{" &
            """activeNotifications"":[{""GUID"":""notification-id"",""referenceGUID"":""reference-id""," &
            """newField"":1}]}}"
        Dim fields As New HashSet(Of String)(Comparer)

        Dim patient As PatientDataInfo = ParsePatientData(ParseJsonElement(json), unknownFields:=fields)
        Dim notification As ActiveNotifications = patient.NotificationHistory.ActiveNotifications(0)

        notification.GUID.Should().Be(expected:="notification-id")
        notification.ReferenceGUID.Should().Be(expected:="reference-id")
        notification.AdditionalProperties.Should().ContainKey(expected:="newField")
        Dim expectation As String() = {"$.notificationHistory.activeNotifications[].newField"}
        fields.Should().BeEquivalentTo(expectation)
    End Sub

    <Fact>
    Public Sub PatientData_RecognizesCaseInsensitiveFieldsAndDoesNotInspectJsonDictionaries()
        Dim json As String = "{""TIMEFORMAT"":""HR_12"",""notificationHistory"":{" &
            """activeNotifications"":[{""additionalInfo"":{""arbitrary"":{ ""value"":1 }}}]}}"
        Dim fields As New HashSet(Of String)(Comparer)

        Dim patient As PatientDataInfo = ParsePatientData(ParseJsonElement(json), unknownFields:=fields)

        patient.TimeFormat.Should().Be(expected:="HR_12")
        fields.Should().BeEmpty()
    End Sub

    <Fact>
    Public Sub PatientData_ReportsUnknownFieldsAndKeepsKnownAndExtensionData()
        Dim json As String = "{""timeFormat"":""HR_12"",""newRoot"":null," &
            """pumpBannerState"":[{""type"":""one"",""newBanner"":1},{""newBanner"":2}]," &
            """markers"":[{""data"":{""dataValues"":{""amount"":3,""newValue"":{}}}}]}"
        Dim fields As New HashSet(Of String)(Comparer)

        Dim patient As PatientDataInfo = ParsePatientData(ParseJsonElement(json), unknownFields:=fields)

        patient.TimeFormat.Should().Be(expected:="HR_12")
        patient.PumpBannerState(0).Type.Should().Be(expected:="one")
        patient.Markers(0).Data.DataValues.AdditionalProperties.Should().ContainKey(expected:="newValue")
        Dim expectation As String() =
            {"$.newRoot", "$.pumpBannerState[].newBanner",
             "$.markers[].data.dataValues.newValue"}
        fields.Should().BeEquivalentTo(expectation)
    End Sub

    <Fact>
    Public Sub ToJson_ThenFromJson_RoundTrips()
        Dim source As New List(Of Integer) From {1, 2, 3}

        Dim json As String = source.ToJson()

        json.FromJson(Of List(Of Integer))().Should().Equal(expected:=source)
    End Sub

    <Fact>
    Public Sub ToJson_WritesIndentedOutputWithNativeNumbers()
        Dim json As String = New Dictionary(Of String, Integer) From {{"a", 1}}.ToJson()

        json.Should().Contain(expected:="""a"": 1")
        json.Should().Contain(expected:=vbCrLf)
    End Sub

    <Fact>
    Public Sub ToJsonElement_JsonText_RemainsStringElement()
        Dim element As JsonElement = "{""a"":1}".ToJsonElement()

        element.ValueKind.Should().Be(expected:=JsonValueKind.String)
        element.GetString().Should().Be(expected:="{""a"":1}")
    End Sub

    <Fact>
    Public Sub ToJsonElement_String_ReturnsStringElement()
        Dim element As JsonElement = "hello".ToJsonElement()

        element.ValueKind.Should().Be(expected:=JsonValueKind.String)
        element.GetString().Should().Be(expected:="hello")
    End Sub

    <Fact>
    Public Sub ToJsonNode_MutationsDoNotChangeSourceElement()
        Dim element As JsonElement = ParseJsonElement(json:="{""value"":1}")
        Dim node As JsonNode = element.ToJsonNode()

        node(propertyName:="value") = JsonValue.Create(value:=2)

        element.GetProperty(propertyName:="value").GetInt32().Should().Be(expected:=1)
        node(propertyName:="value").GetValue(Of Integer)().Should().Be(expected:=2)
    End Sub

    <Fact>
    Public Sub ToJsonNode_NullAndUndefined_AreDistinct()
        Dim nullNode As JsonNode = ParseJsonElement(json:="null").ToJsonNode()
        nullNode.Should().BeNull()

        Dim undefined As JsonElement

        Dim convert As Func(Of JsonNode) =
            Function()
                Return undefined.ToJsonNode()
            End Function
        convert.Should().Throw(Of InvalidOperationException)()
    End Sub

    <Theory>
    <InlineData("""hello""")>
    <InlineData("""""")>
    <InlineData("123.5")>
    <InlineData("true")>
    <InlineData("false")>
    <InlineData("[]")>
    <InlineData("{}")>
    Public Sub ToJsonNode_PreservesJsonValue(json As String)
        Dim node As JsonNode = ParseJsonElement(json).ToJsonNode()

        node.ToJsonString().Should().Be(expected:=json)
    End Sub

    <Fact>
    Public Sub ToStringDictionary_Element_SkipsNullsAndKeepsRawText()
        Dim dict As Dictionary(Of String, String) =
            ParseJsonElement(json:="{""s"":""x"",""n"":1,""t"":true,""o"":{""k"":1},""z"":null}").ToStringDictionary()

        dict(key:="s").Should().Be(expected:="x")
        dict(key:="n").Should().Be(expected:="1")
        dict(key:="t").Should().Be(expected:="True")
        dict(key:="o").Should().Be(expected:="{""k"":1}")
        dict.ContainsKey(key:="z").Should().BeFalse()
    End Sub

    <Fact>
    Public Sub ToStringDictionary_InvalidJson_ReturnsEmpty()
        Dim invalid As String = "not json"

        invalid.ToStringDictionary().Should().BeEmpty()
    End Sub

    <Fact>
    Public Sub ToStringDictionary_Json_ConvertsValues()
        Dim dict As Dictionary(Of String, String) =
            "{""s"":""x"",""n"":1,""t"":true,""o"":{""k"":1},""z"":null}".ToStringDictionary()

        dict(key:="s").Should().Be(expected:="x")
        dict(key:="n").Should().Be(expected:="1")
        dict(key:="t").Should().Be(expected:="True")
        dict(key:="o").Should().Be(expected:="{""k"":1}")
        dict(key:="z").Should().BeEmpty()
    End Sub

    <Fact>
    Public Sub TryGetStringProperty_ExistingProperty_ReturnsTrue()
        Dim value As String = Nothing

        ParseJsonElement(json:="{""a"":""x""}").TryGetStringProperty(propertyName:="a", value).Should().BeTrue()

        value.Should().Be(expected:="x")
    End Sub

    <Theory>
    <InlineData("{""a"":""x""}", "missing")>
    <InlineData("{""a"":""""}", "a")>
    <InlineData("{""a"":null}", "a")>
    <InlineData("{}", "a")>
    Public Sub TryGetStringProperty_MissingOrEmpty_ReturnsFalse(json As String, propertyName As String)
        Dim value As String = "preset"

        ParseJsonElement(json).TryGetStringProperty(propertyName, value).Should().BeFalse()

        value.Should().BeNull()
    End Sub

End Class
