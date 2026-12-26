namespace NvtFwCombiner.Domain.Composition;

/// <summary>Closed invalid-character policy for an unrendered v2 output-name template.</summary>
public enum CompiledOutputInvalidCharacterPolicy
{
    /// <inheritdoc/>
    Reject,
    /// <inheritdoc/>
    ReplaceUnderscore,
}

/// <summary>Closed renderer selected from the profile-owned output-name contract.</summary>
public enum CompiledOutputNameRendererKind
{
    /// <summary>A literal, token-free profile filename.</summary>
    Static,
    /// <summary>A token template retained for a future renderer and not runtime executable.</summary>
    DeferredTokenTemplate,
    /// <summary>The fixed, evidence-backed AB Code filename contract.</summary>
    AbCodeV1,
    /// <summary>The canonical normal FlashCode filename contract.</summary>
    NormalFlashCodeV1,
    /// <summary>The canonical TP-firmware filename contract.</summary>
    TpFirmwareV1,
}

/// <summary>Closed output artifact selected by one typed naming rule.</summary>
public enum CompiledOutputArtifactType
{
    /// <summary>No typed artifact was declared by a legacy profile schema.</summary>
    Unspecified,
    /// <summary>A normal combined FlashCode image.</summary>
    FlashCode,
    /// <summary>A TP-firmware image.</summary>
    TpFirmware,
}

/// <summary>Closed execution fact used to resolve one output-name token.</summary>
public enum CompiledOutputTokenSourceKind
{
    /// <summary>No typed source was declared by a legacy profile schema.</summary>
    Unspecified,
    /// <summary>The canonical IC identity retained by the compiled composition.</summary>
    CompiledIc,
    /// <summary>Legacy serialized identifier for the local calendar date of the captured run instant.</summary>
    RunDateUtc,
    /// <summary>The DPCMI version projected from one accepted metadata binding.</summary>
    DpcmiVersion,
    /// <summary>The TP version projected from one accepted FirmwareConfig binding.</summary>
    FirmwareConfigTpVersion,
}

/// <summary>Closed behavior when one compiled output-name token has no accepted value.</summary>
public enum CompiledOutputTokenMissingPolicy
{
    /// <summary>The output name cannot be resolved without this token.</summary>
    Block,
    /// <summary>The compiled contract supplies one exact literal placeholder.</summary>
    UsePlaceholder,
}

/// <summary>One compiled token reference and its explicit missing-value behavior.</summary>
public sealed record CompiledOutputTokenRequirement
{
    internal CompiledOutputTokenRequirement(
        string tokenId,
        CompiledOutputTokenSourceKind sourceKind,
        string? metadataBindingId,
        CompiledOutputTokenMissingPolicy missingPolicy,
        string? placeholder,
        string? metadataSpaceId = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tokenId);
        ClosedEnum.ThrowIfUndefined(sourceKind, "Unknown output token source kind.");

        bool isMetadataSource = sourceKind is
            CompiledOutputTokenSourceKind.DpcmiVersion or
            CompiledOutputTokenSourceKind.FirmwareConfigTpVersion;
        if (isMetadataSource)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(metadataBindingId);
            ArgumentException.ThrowIfNullOrWhiteSpace(metadataSpaceId);
        }
        else if (metadataBindingId is not null || metadataSpaceId is not null)
        {
            throw new ArgumentException(
                "Only metadata-backed output tokens can declare metadata binding authority.",
                nameof(metadataBindingId));
        }

        ClosedEnum.ThrowIfUndefined(missingPolicy, "Unknown output token missing policy.");

        if (missingPolicy == CompiledOutputTokenMissingPolicy.UsePlaceholder)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(placeholder);
        }
        else if (placeholder is not null)
        {
            throw new ArgumentException(
                "Blocking output-name tokens cannot declare a placeholder.",
                nameof(placeholder));
        }

        TokenId = tokenId;
        SourceKind = sourceKind;
        MetadataBindingId = metadataBindingId;
        MetadataSpaceId = metadataSpaceId;
        MissingPolicy = missingPolicy;
        Placeholder = placeholder;
    }

    /// <summary>Canonical token identifier from the compiled template.</summary>
    public string TokenId { get; }

    /// <summary>Typed execution fact that owns this token value.</summary>
    public CompiledOutputTokenSourceKind SourceKind { get; }

    /// <summary>Profile metadata binding used only by metadata-backed sources.</summary>
    public string? MetadataBindingId { get; }

    /// <summary>Exact compiled input space selected by the profile metadata binding.</summary>
    public string? MetadataSpaceId { get; }

    /// <summary>Explicit behavior when accepted inspection has no value.</summary>
    public CompiledOutputTokenMissingPolicy MissingPolicy { get; }

    /// <summary>Exact literal used only by <see cref="CompiledOutputTokenMissingPolicy.UsePlaceholder"/>.</summary>
    public string? Placeholder { get; }
}

/// <summary>Profile-owned output naming requirements retained for runtime rendering.</summary>
public sealed class CompiledOutputNamingRequirement
{
    /// <summary>Stable canonical rule id for normal FlashCode naming.</summary>
    public const string NormalFlashCodeV1RuleId = "normal-flashcode-v1";

    /// <summary>Stable canonical rule id for TP-firmware naming.</summary>
    public const string TpFirmwareV1RuleId = "tp-firmware-v1";

    private const string AbFlashCodePrefix = "NT{ic}_FlashCode_A_{dp-a}{tp-a}_B_{dp-b}{tp-b}";
    private const string NormalFlashCodePrefix = "{ic}_FlashCode_D{dp-version}T{tp-version}";
    private const string DateSuffix = "_{date}.bin";

    /// <summary>Canonical template for the AB Code v1 execution-path renderer.</summary>
    public const string AbCodeV1Template = AbFlashCodePrefix + DateSuffix;

    /// <summary>Canonical normal FlashCode name rendered from DPCMI and FirmwareConfig facts.</summary>
    public const string NormalFlashCodeV1Template = NormalFlashCodePrefix + DateSuffix;

    /// <summary>Canonical TP-firmware name rendered from FirmwareConfig facts.</summary>
    public const string TpFirmwareV1Template =
        "{ic}_TPFW_T{tp-version}_{date}.bin";

    /// <summary>TP-only AB intermediate named with the primary's bank TP tokens.</summary>
    public const string AbTpFirmwareV1Template = "NT{ic}_TPFW_A_{tp-a}_B_{tp-b}_{date}.bin";

    private static readonly string[] s_abCodeV1TokenIds = ["date", "dp-a", "dp-b", "ic", "tp-a", "tp-b"];
    private static readonly string[] s_normalFlashCodeV1TokenIds = ["date", "dp-version", "ic", "tp-version"];
    private static readonly string[] s_tpFirmwareV1TokenIds = ["date", "ic", "tp-version"];
    private static readonly string[] s_abTpFirmwareV1TokenIds = ["date", "ic", "tp-a", "tp-b"];
    private static readonly System.Buffers.SearchValues<char> s_windowsInvalidFileNameCharacters = System.Buffers.SearchValues.Create("<>\"|?*");
    private static readonly char[] WindowsInvalidFileNameCharacters = ['<', '>', '"', '|', '?', '*'];

    private readonly string[] _requiredTokenIds;
    private readonly (string BindingId, string TokenId, string MissingValue, string Template)? _ldcVersionPart;

    internal CompiledOutputNamingRequirement(
        string fileNameTemplate,
        bool allowOverride,
        CompiledOutputInvalidCharacterPolicy invalidCharacterPolicy,
        IEnumerable<string> requiredTokenIds)
        : this(
            fileNameTemplate,
            allowOverride,
            invalidCharacterPolicy,
            requiredTokenIds,
            ruleId: null,
            CompiledOutputArtifactType.Unspecified,
            tokenRequirements: null)
    {
    }

    internal CompiledOutputNamingRequirement(
        string fileNameTemplate,
        bool allowOverride,
        CompiledOutputInvalidCharacterPolicy invalidCharacterPolicy,
        IEnumerable<string> requiredTokenIds,
        string? ruleId,
        CompiledOutputArtifactType outputArtifactType,
        IEnumerable<CompiledOutputTokenRequirement>? tokenRequirements,
        bool ldcVersionNamingEnabled = true)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fileNameTemplate);
        DomainInvariant.Reject(
            FileNameRules.HasPathOrControlSyntax(fileNameTemplate),
            "Output file-name templates must not contain path or control syntax.", nameof(fileNameTemplate));

        ClosedEnum.ThrowIfUndefined(invalidCharacterPolicy, "Unknown output invalid-character policy.");

        ClosedEnum.ThrowIfUndefined(outputArtifactType, "Unknown compiled output artifact type.");

        bool hasTypedRule = ruleId is not null;
        if (hasTypedRule)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(ruleId);
            DomainInvariant.Reject(
                outputArtifactType == CompiledOutputArtifactType.Unspecified ||
                tokenRequirements is null,
                "Typed output naming requires one rule id, artifact type, and token requirement set.",
                nameof(ruleId));
        }
        else if (outputArtifactType != CompiledOutputArtifactType.Unspecified ||
                 tokenRequirements is not null)
        {
            throw new ArgumentException(
                "Legacy output naming cannot declare partial typed authority.",
                nameof(ruleId));
        }

        _requiredTokenIds = ImmutableStringSnapshot.Create(
            requiredTokenIds,
            nameof(requiredTokenIds),
            null,
            "Identifiers must be non-empty values.",
            "Identifiers must be ordinally unique.");
        foreach (string tokenId in _requiredTokenIds)
        {
            ValidateTokenId(tokenId, nameof(requiredTokenIds));
        }

        string[] templateTokenIds = ExtractTokenIds(fileNameTemplate);
        DomainInvariant.Reject(
            !templateTokenIds.SequenceEqual(_requiredTokenIds, StringComparer.Ordinal),
            "Output template tokens must exactly match required token ids.",
            nameof(requiredTokenIds));

        ValidateWindowsTemplateSafety(fileNameTemplate, invalidCharacterPolicy, nameof(fileNameTemplate));

        FileNameTemplate = fileNameTemplate;
        AllowOverride = allowOverride;
        InvalidCharacterPolicy = invalidCharacterPolicy;
        RuleId = ruleId;
        OutputArtifactType = outputArtifactType;
        RendererKind = ResolveRendererKind(
            fileNameTemplate,
            invalidCharacterPolicy,
            _requiredTokenIds,
            ruleId,
            outputArtifactType);
        CompiledOutputTokenRequirement[] tokenRequirementsSnapshot = tokenRequirements is null
            ? CreateLegacyTokenRequirements(RendererKind, _requiredTokenIds)
            : ValidateTypedTokenRequirements(
                RendererKind,
                _requiredTokenIds,
                tokenRequirements);
        TokenRequirements = Array.AsReadOnly(tokenRequirementsSnapshot);
        if (ldcVersionNamingEnabled && (IsAbFlashCode || RendererKind == CompiledOutputNameRendererKind.NormalFlashCodeV1))
        {
            const string TokenId = "ldc-version";
            string prefix = IsAbFlashCode ? AbFlashCodePrefix : NormalFlashCodePrefix;
            _ldcVersionPart = ("ldc-version-display", TokenId, "xx", prefix + "L{" + TokenId + "}" + DateSuffix);
        }
    }

    /// <summary>Unrendered profile filename template.</summary>
    public string FileNameTemplate { get; }

    /// <summary>Optional primary name when inspection supplies an authorized LDC source.</summary>
    /// <remarks>A method, so the part derived from the rule does not enter the serialized requirement.</remarks>
    public (string BindingId, string TokenId, string MissingValue, string Template)? FindLdcVersionPart()
    {
        return _ldcVersionPart;
    }

    /// <summary>Inspection admission depends on selected inputs even when LDC naming is disabled.</summary>
    public bool RequiresAcceptedInspection(IEnumerable<string> inputSpaceIds)
    {
        ArgumentNullException.ThrowIfNull(inputSpaceIds);
        return RendererKind is CompiledOutputNameRendererKind.NormalFlashCodeV1 or CompiledOutputNameRendererKind.TpFirmwareV1 ||
            (RendererKind == CompiledOutputNameRendererKind.AbCodeV1 &&
                inputSpaceIds.Contains(CompositionAddressSpaceIds.LdcInput, StringComparer.Ordinal));
    }

    /// <summary>Whether a later runtime may accept an owner-approved filename override.</summary>
    public bool AllowOverride { get; }

    /// <summary>Closed policy for invalid rendered filename characters.</summary>
    public CompiledOutputInvalidCharacterPolicy InvalidCharacterPolicy { get; }

    /// <summary>Stable profile-declared rule id, or null for legacy schemas.</summary>
    public string? RuleId { get; }

    /// <summary>Closed profile-declared output artifact type.</summary>
    public CompiledOutputArtifactType OutputArtifactType { get; }

    /// <summary>Typed rendering behavior admitted by the compiled output contract.</summary>
    public CompiledOutputNameRendererKind RendererKind { get; }

    /// <summary>Identifies primary AB FlashCode naming; the bank-token TPFW declaration is delivery-only.</summary>
    public bool IsAbFlashCode => RendererKind == CompiledOutputNameRendererKind.AbCodeV1 &&
        OutputArtifactType != CompiledOutputArtifactType.TpFirmware;

    /// <summary>Token references and explicit missing-value behavior in canonical token-id order.</summary>
    public IReadOnlyList<CompiledOutputTokenRequirement> TokenRequirements { get; }

    /// <summary>Validates a literal runtime output filename under the closed Windows-safe V2 policy.</summary>
    public static void ValidateRuntimeLiteralFileName(string fileName, string parameterName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName, parameterName);
        DomainInvariant.Reject(
            FileNameRules.HasPathOrControlSyntax(fileName),
            "Runtime output file names must not contain path or control syntax.",
            parameterName);

        ValidateWindowsTemplateSafety(
            fileName,
            CompiledOutputInvalidCharacterPolicy.Reject,
            parameterName);
    }

    /// <summary>Validates the canonical IC identity required by compiled dynamic renderers.</summary>
    public static void ValidateCanonicalIcIdentity(
        string icId,
        string parameterName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(icId, parameterName);
        const string Prefix = "NT";
        // Five digits, optionally followed by a two-letter variant such as NT51928BT.
        DomainInvariant.Reject(
            icId.Length is not (7 or 9) ||
            !icId.StartsWith(Prefix, StringComparison.Ordinal) ||
            icId.AsSpan(Prefix.Length, 5).IndexOfAnyExceptInRange('0', '9') >= 0 ||
            icId.AsSpan(7).IndexOfAnyExceptInRange('A', 'Z') >= 0,
            "Compiled output naming requires a canonical NTxxxxx or NTxxxxxXX IC identity.",
            parameterName);
    }

    private static CompiledOutputNameRendererKind ResolveRendererKind(
        string fileNameTemplate,
        CompiledOutputInvalidCharacterPolicy invalidCharacterPolicy,
        string[] requiredTokenIds,
        string? ruleId,
        CompiledOutputArtifactType outputArtifactType)
    {
        return invalidCharacterPolicy switch
        {
            CompiledOutputInvalidCharacterPolicy.Reject
                when StringComparer.Ordinal.Equals(ruleId, NormalFlashCodeV1RuleId) &&
                     outputArtifactType == CompiledOutputArtifactType.FlashCode &&
                     IsContract(
                         fileNameTemplate,
                         requiredTokenIds,
                         NormalFlashCodeV1Template,
                         s_normalFlashCodeV1TokenIds) =>
                    CompiledOutputNameRendererKind.NormalFlashCodeV1,
            CompiledOutputInvalidCharacterPolicy.Reject
                when StringComparer.Ordinal.Equals(ruleId, TpFirmwareV1RuleId) &&
                     outputArtifactType == CompiledOutputArtifactType.TpFirmware &&
                     IsContract(
                         fileNameTemplate,
                         requiredTokenIds,
                         TpFirmwareV1Template,
                         s_tpFirmwareV1TokenIds) =>
                    CompiledOutputNameRendererKind.TpFirmwareV1,
            CompiledOutputInvalidCharacterPolicy.Reject
                when StringComparer.Ordinal.Equals(ruleId, TpFirmwareV1RuleId) &&
                     outputArtifactType == CompiledOutputArtifactType.TpFirmware &&
                     IsContract(fileNameTemplate, requiredTokenIds, AbTpFirmwareV1Template, s_abTpFirmwareV1TokenIds) =>
                    CompiledOutputNameRendererKind.AbCodeV1,
            CompiledOutputInvalidCharacterPolicy.Reject
                when ruleId is not null =>
                    throw new ArgumentException(
                        "Typed output naming must match one canonical rule, artifact, template, and token contract.",
                        nameof(ruleId)),
            CompiledOutputInvalidCharacterPolicy.Reject
                when IsContract(fileNameTemplate, requiredTokenIds, AbCodeV1Template, s_abCodeV1TokenIds) =>
                    CompiledOutputNameRendererKind.AbCodeV1,
            CompiledOutputInvalidCharacterPolicy.Reject or
                CompiledOutputInvalidCharacterPolicy.ReplaceUnderscore =>
                    requiredTokenIds.Length == 0
                        ? CompiledOutputNameRendererKind.Static
                        : CompiledOutputNameRendererKind.DeferredTokenTemplate,
            _ => throw new ArgumentOutOfRangeException(
                nameof(invalidCharacterPolicy),
                invalidCharacterPolicy,
                "Unknown output invalid-character policy."),
        };
    }

    private static bool IsContract(
        string actualTemplate,
        string[] actualTokenIds,
        string expectedTemplate,
        string[] expectedTokenIds)
    {
        return string.Equals(actualTemplate, expectedTemplate, StringComparison.Ordinal) &&
               actualTokenIds.SequenceEqual(expectedTokenIds, StringComparer.Ordinal);
    }

    private static CompiledOutputTokenRequirement[] CreateLegacyTokenRequirements(
        CompiledOutputNameRendererKind rendererKind,
        IEnumerable<string> requiredTokenIds)
    {
        return
        [
            .. requiredTokenIds.Select(tokenId =>
            {
                string? placeholder = rendererKind switch
                {
                    CompiledOutputNameRendererKind.AbCodeV1 => tokenId switch
                    {
                        "dp-a" or "dp-b" => "Dxxxx",
                        "tp-a" or "tp-b" => "Txxxx",
                        _ => null,
                    },
                    CompiledOutputNameRendererKind.Static or
                        CompiledOutputNameRendererKind.DeferredTokenTemplate or
                        CompiledOutputNameRendererKind.NormalFlashCodeV1 or
                        CompiledOutputNameRendererKind.TpFirmwareV1 => null,
                    _ => throw new ArgumentOutOfRangeException(
                        nameof(rendererKind),
                        rendererKind,
                        "Unknown output renderer kind."),
                };
                return new CompiledOutputTokenRequirement(
                    tokenId,
                    CompiledOutputTokenSourceKind.Unspecified,
                    metadataBindingId: null,
                    placeholder is null
                        ? CompiledOutputTokenMissingPolicy.Block
                        : CompiledOutputTokenMissingPolicy.UsePlaceholder,
                    placeholder,
                    metadataSpaceId: null);
            }),
        ];
    }

    private static CompiledOutputTokenRequirement[] ValidateTypedTokenRequirements(
        CompiledOutputNameRendererKind rendererKind,
        string[] requiredTokenIds,
        IEnumerable<CompiledOutputTokenRequirement> tokenRequirements)
    {
        CompiledOutputTokenRequirement[] requirements = [.. tokenRequirements];
        DomainInvariant.Reject(
            requirements.Any(static requirement => requirement is null),
            "Compiled output token requirements cannot contain null.",
            nameof(tokenRequirements));

        Array.Sort(
            requirements,
            static (left, right) =>
                StringComparer.Ordinal.Compare(left.TokenId, right.TokenId));
        DomainInvariant.Reject(
            !requirements.Select(static requirement => requirement.TokenId)
            .SequenceEqual(requiredTokenIds, StringComparer.Ordinal),
            "Typed output token requirements must exactly match the template token ids.",
            nameof(tokenRequirements));

        foreach (CompiledOutputTokenRequirement requirement in requirements)
        {
            ValidateCanonicalTokenRequirement(rendererKind, requirement);
        }

        return requirements;
    }

    private static void ValidateCanonicalTokenRequirement(
        CompiledOutputNameRendererKind rendererKind,
        CompiledOutputTokenRequirement requirement)
    {
        (CompiledOutputTokenSourceKind expectedSource,
            CompiledOutputTokenMissingPolicy expectedMissing,
            string? expectedPlaceholder) = (rendererKind, requirement.TokenId) switch
            {
                (_, "date") => (
                    CompiledOutputTokenSourceKind.RunDateUtc,
                    CompiledOutputTokenMissingPolicy.Block,
                    null),
                (_, "ic") => (
                    CompiledOutputTokenSourceKind.CompiledIc,
                    CompiledOutputTokenMissingPolicy.Block,
                    null),
                // A layout that declares no DP version offset names the output with the placeholder only.
                (CompiledOutputNameRendererKind.NormalFlashCodeV1, "dp-version")
                    when requirement.SourceKind == CompiledOutputTokenSourceKind.Unspecified => (
                    CompiledOutputTokenSourceKind.Unspecified,
                    CompiledOutputTokenMissingPolicy.UsePlaceholder,
                    "xxxx"),
                (CompiledOutputNameRendererKind.NormalFlashCodeV1, "dp-version") => (
                    CompiledOutputTokenSourceKind.DpcmiVersion,
                    CompiledOutputTokenMissingPolicy.UsePlaceholder,
                    "xxxx"),
                (CompiledOutputNameRendererKind.NormalFlashCodeV1 or
                    CompiledOutputNameRendererKind.TpFirmwareV1, "tp-version") => (
                    CompiledOutputTokenSourceKind.FirmwareConfigTpVersion,
                    CompiledOutputTokenMissingPolicy.UsePlaceholder,
                    "xxxx"),
                (CompiledOutputNameRendererKind.AbCodeV1, "tp-a" or "tp-b") => (
                    CompiledOutputTokenSourceKind.Unspecified,
                    CompiledOutputTokenMissingPolicy.UsePlaceholder,
                    "Txxxx"),
                _ => throw new ArgumentException(
                    "Typed output token is not part of the selected canonical renderer.",
                    nameof(requirement)),
            };
        DomainInvariant.Reject(
            requirement.SourceKind != expectedSource ||
            requirement.MissingPolicy != expectedMissing ||
            !StringComparer.Ordinal.Equals(requirement.Placeholder, expectedPlaceholder),
            "Typed output token source and missing policy must match the selected canonical renderer.",
            nameof(requirement));
    }

    private static string[] ExtractTokenIds(string template)
    {
        var tokenIds = new HashSet<string>(StringComparer.Ordinal);
        for (int index = 0; index < template.Length; index++)
        {
            char current = template[index];
            DomainInvariant.Reject(
                current == '}',
                "Output templates cannot contain an unmatched closing token brace.", nameof(template));

            if (current != '{')
            {
                continue;
            }

            int close = template.IndexOf('}', index + 1);
            DomainInvariant.Reject(
                close < 0 || close == index + 1,
                "Output templates require non-empty closed token braces.", nameof(template));

            string tokenId = template[(index + 1)..close];
            DomainInvariant.Reject(
                tokenId.Any(char.IsWhiteSpace) || tokenId.IndexOfAny(['{', '}']) >= 0,
                "Output template token ids cannot contain whitespace or braces.", nameof(template));

            ValidateTokenId(tokenId, nameof(template));
            _ = tokenIds.Add(tokenId);
            index = close;
        }

        return [.. tokenIds.Order(StringComparer.Ordinal)];
    }

    private static void ValidateTokenId(string tokenId, string parameterName)
    {
        DomainInvariant.Reject(
            tokenId.Length == 0 || tokenId[0] is < 'a' or > 'z' || tokenId[^1] == '-',
            "Output template token ids must use canonical profile ids.", parameterName);

        bool previousHyphen = false;
        foreach (char character in tokenId[1..])
        {
            bool isLowercaseLetter = character is >= 'a' and <= 'z';
            bool isDigit = character is >= '0' and <= '9';
            DomainInvariant.Reject(
                !isLowercaseLetter && !isDigit && character != '-',
                "Output template token ids must use canonical profile ids.", parameterName);

            DomainInvariant.Reject(
                character == '-' && previousHyphen,
                "Output template token ids must use canonical profile ids.", parameterName);

            previousHyphen = character == '-';
        }
    }

    private static void ValidateWindowsTemplateSafety(
        string template,
        CompiledOutputInvalidCharacterPolicy invalidCharacterPolicy,
        string parameterName)
    {
        string candidate = ReplaceTokenOccurrences(template);
        if (invalidCharacterPolicy == CompiledOutputInvalidCharacterPolicy.ReplaceUnderscore)
        {
            candidate = string.Create(candidate.Length, candidate, static (destination, source) =>
            {
                for (int index = 0; index < source.Length; index++)
                {
                    destination[index] = Array.IndexOf(WindowsInvalidFileNameCharacters, source[index]) >= 0
                        ? '_'
                        : source[index];
                }
            });
        }
        else if (candidate.AsSpan().IndexOfAny(s_windowsInvalidFileNameCharacters) >= 0)
        {
            throw new ArgumentException(
                "Reject output policy cannot declare invalid filename characters.",
                parameterName);
        }

        DomainInvariant.Reject(
            candidate.Length == 0 || candidate is "." or ".." ||
            candidate.EndsWith(' ') || candidate.EndsWith('.') || IsWindowsReservedDeviceName(candidate),
            "Output templates must be safe Windows file names after token rendering.",
            parameterName);
    }

    private static string ReplaceTokenOccurrences(string template)
    {
        var builder = new System.Text.StringBuilder(template.Length);
        for (int index = 0; index < template.Length; index++)
        {
            if (template[index] != '{')
            {
                _ = builder.Append(template[index]);
                continue;
            }

            int close = template.IndexOf('}', index + 1);
            _ = builder.Append('x');
            index = close;
        }

        return builder.ToString();
    }

    private static bool IsWindowsReservedDeviceName(string fileName)
    {
        string stem = fileName.Split('.', 2, StringSplitOptions.None)[0];
        return stem.Equals("CON", StringComparison.OrdinalIgnoreCase) ||
            stem.Equals("PRN", StringComparison.OrdinalIgnoreCase) ||
            stem.Equals("AUX", StringComparison.OrdinalIgnoreCase) ||
            stem.Equals("NUL", StringComparison.OrdinalIgnoreCase) ||
            (stem.Length == 4 &&
             (stem.StartsWith("COM", StringComparison.OrdinalIgnoreCase) ||
              stem.StartsWith("LPT", StringComparison.OrdinalIgnoreCase)) &&
             IsWindowsDeviceNumber(stem[3]));
    }

    private static bool IsWindowsDeviceNumber(char value)
    {
        return value is (>= '1' and <= '9') or '\u00B9' or '\u00B2' or '\u00B3';
    }
}
