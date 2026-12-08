"""Per-IC Common FW floors share admission between the formatter and checker."""

import copy
import json
from pathlib import Path

import pytest
import jsonschema

from scripts import check_ic_files, ic_files


ROOT = Path(__file__).resolve().parents[2] / "profiles/ic-files"


@pytest.mark.parametrize(
    "value",
    [
        "1.0", "invalid", "2.0.0.0", 2, "0.255.255", "256.0.0",
        " 2.0.0", "2.0.0 ", "\n2.0.0", "2.0.0\n", "\r\n2.0.0", "2.0.0\r\n",
        "+2.0.0", "FW2.0.0",
    ],
)
def test_invalid_floor_is_rejected(value):
    document = {"ic": ["NT51932"], "minimum-common-fw-version": {"NT51932": value}}
    with pytest.raises(ValueError, match="minimum-common-fw-version"):
        ic_files.check_minimum_common_fw_versions(document)


def test_unknown_ic_key_is_rejected():
    document = {"ic": ["NT51932"], "minimum-common-fw-version": {"NT51929": "2.0.0"}}
    with pytest.raises(ValueError, match="unknown IC key"):
        ic_files.check_minimum_common_fw_versions(document)


@pytest.mark.parametrize("ic", ["NT51925", "NT51926"])
@pytest.mark.parametrize("floor", [None, "1.0.0", "2.0.0"])
def test_distinct_intervals_require_the_lowest_start(ic, floor):
    document = check_ic_files.load_yaml(ROOT / "ic" / (ic.lower() + ".yaml"))
    if floor is not None:
        document["minimum-common-fw-version"] = {ic: floor}
    if floor == "2.0.0":
        with pytest.raises(ValueError, match="differs from lowest interval start"):
            ic_files.check_minimum_common_fw_versions(document)
    else:
        ic_files.check_minimum_common_fw_versions(document)


def test_single_profile_route_bound_does_not_override_a_higher_floor():
    document = check_ic_files.load_yaml(ROOT / "ic/nt51929.yaml")
    ic_files.check_minimum_common_fw_versions(document)


@pytest.mark.parametrize("fallback", [False, True])
def test_schema_accepts_the_map_and_rejects_bad_version_shapes(fallback):
    schema = json.loads((ROOT / "schema/ic.schema.json").read_text(encoding="utf-8"))[
        "properties"
    ]["minimum-common-fw-version"]
    document = {"NT51932": "2.0.0"}
    if fallback:
        check_ic_files.fallback_schema_check(document, schema)
        changed = copy.deepcopy(document)
        changed["NT51932"] = "2.0"
        with pytest.raises(ValueError, match="structural schema check failed"):
            check_ic_files.fallback_schema_check(changed, schema)
    else:
        validator = jsonschema.Draft202012Validator(schema)
        validator.validate(document)
        document["NT51932"] = "2.0"
        with pytest.raises(
            jsonschema.ValidationError, match="does not match"
        ):
            validator.validate(document)
