# Copyright (c) 2026. All rights reserved.
"""Exact V2 operation traces for published map-bound and ordinary CtrlRAM routes."""

from __future__ import annotations

import copy
from collections import Counter


def required(row, profile):
    return (row["workflow"] == "standard-merge"
            or row["workflow"] == "ab-merge"
            or (row["workflow"] == "ctrlram-replace" and len(row["profiles"]) == 1))


def value(profile, layouts=None):
    overlay = layouts and all(plan['steps'] and
                              plan['steps'][0]['kind'] == 'overlay' and
                              all(step['kind'] == 'copy' for step in plan['steps'][1:])
                              for plan in layouts.values())
    trace = {
        "operations": [{"operation-id": item["operationId"], "sequence": item["sequence"],
                        "reason": item["reason"]} for item in profile["operations"]],
        "validations": [{"rule-id": item["ruleId"], "issue-code": item["issueCode"],
                         "view-id": item["viewId"]} for item in profile.get("validations", [])],
    }
    if overlay:
        trace['operations'] = [{'operation-id': 'overlay-selected-inputs', 'sequence': 100,
                                'reason': 'Exclusive merge of all selected immutable inputs at their own addresses.'}]
        copies = {step['id']: step for plan in layouts.values() for step in plan['steps'][1:]}
        trace['operations'].extend({'operation-id': step['id'], 'sequence': index * 100,
                                    'reason': 'Paste the optional primary LDC window at the same flash address for the observed TP IC count.'}
                                   for index, step in enumerate(copies.values(), 2))
    elif layouts and all(plan['kind'] == 'standard-merge' and all(step['kind'] == 'copy' for step in plan['steps'])
                         and plan['initial'].get('length') == {'inputs': 'longest'}
                         for plan in layouts.values()):
        copies = {step['id']: step for plan in layouts.values() for step in plan['steps']}
        existing = {item['operation-id']: item for item in trace['operations']}
        trace['operations'] = [dict(existing[step['id']]) if step['id'] in existing else
                               {'operation-id': step['id'], 'sequence': index * 100,
                                'reason': 'Replace the optional primary LDC window after DP and TP.'}
                               for index, step in enumerate(copies.values(), 1)]
    ldc = next((step for plan in (layouts or {}).values() for step in plan['pre']
                if step.get('from') == {'space': 'ldc-input', 'region': 'ldc-code'}), None)
    if ldc:
        trace['validations'].append({'rule-id': ldc['id'], 'issue-code': ldc['diagnostic'],
                                     'view-id': 'ldc-source'})
    pastes = [step for plan in (layouts or {}).values() for step in plan['steps']
              if plan['kind'] == 'ab-merge' and step.get('from', {}).get('space') == 'ldc-input']
    if pastes:
        # NT51951 AB Merge pastes optional LDC windows right after the TP overlays.
        plan, = layouts.values()
        index = [item['operation-id'] for item in trace['operations']].index(
            plan['steps'][plan['steps'].index(pastes[0]) - 1]['id'])
        base = trace['operations'][index]['sequence']
        trace['operations'][index + 1:index + 1] = [
            {'operation-id': step['id'], 'sequence': base + 10 * number,
             'reason': 'Paste the optional ' + ('backup' if step['id'].startswith('copy-ldc-bk-') else 'primary')
                       + ' LDC window at the same flash address'
                       + ('.' if step['id'].startswith('copy-ldc-bk-') else ' for the observed TP IC count.')}
            for number, step in enumerate(pastes, 1)]
    if layouts:
        for field, identity, plan_identity in (("operations", "operation-id", "id"),
                                              ("validations", "issue-code", "diagnostic")):
            for item in trace[field]:
                used = [layout for layout, plan in layouts.items()
                        if any(step.get(plan_identity) == item[identity]
                               for stage in ("pre", "steps", "post") for step in plan[stage])]
                if not used:
                    raise ValueError("Unused V2 static trace entry: " + item[identity])
                if len(used) != len(layouts):
                    item["layouts"] = used
    return trace


def layout_plans(row, documents):
    if row["workflow"] not in ("standard-merge", "ab-merge"):
        return None
    rules = {document["rule"]: document for document in documents.values() if "rule" in document}
    plans = {selection["layout"]: copy.deepcopy(next(plan for plan in rules[selection["rule"]]["plans"]
                                                    if plan["id"] == selection["plan"]))
             for selection in row["selections"]}
    if row["workflow"] == "ab-merge":
        # Only an AB plan with optional LDC pastes extends its V2 trace.
        return plans if len(plans) == 1 and any(step.get("from", {}).get("space") == "ldc-input"
                                                for plan in plans.values() for step in plan["steps"]) else None
    for layout, plan in plans.items():
        plan['pre'] = [step for step in plan['pre']
                       if step.get('when', {}).get('kind') != 'present' or any(
                           step['when']['fact'] in selection['facts'] for selection in row['selections']
                           if selection['layout'] == layout)]
    return plans


def check_membership(row, layout, plan, facts, matches):
    """Consume exactly the selected layout's trace, including absent optional inputs."""
    inputs = {item["id"]: item for item in layout.get("inputs", [])}
    steps = [step for stage in ("pre", "steps", "post") for step in plan[stage]]
    for profile in row["profiles"]:
        if "static-trace" not in profile:
            continue
        trace = profile["static-trace"]
        operations = [item["operation-id"] for item in trace["operations"]
                      if layout["id"] in item.get("layouts", [layout["id"]])]
        expected = []
        validations = []
        for step in steps:
            if matches(step.get("when", []), facts):
                if step["kind"] == "check-non-uniform":
                    validations.append(step["diagnostic"])
                elif step["kind"] != "initialize":
                    expected.append(step["id"])
            else:
                when = step.get("when", [])
                terms = when if isinstance(when, list) else [when]
                present = next((term for term in terms if term.get("kind") == "present"), None)
                if present is None or any(term.get("kind") not in {"present", "equals"} for term in terms):
                    continue
                input_id = present["fact"]
                declared = inputs.get(input_id, {})
                if (input_id in plan["uses-inputs"] and declared.get("required") is False
                        and declared.get("count", {}).get("min") == 0):
                    if step['kind'] == 'check-non-uniform' and any(
                            item['issue-code'] == step['diagnostic'] for item in trace['validations']):
                        validations.append(step['diagnostic'])
                    elif step["id"] in operations:
                        expected.append(step["id"])
        if Counter(operations) != Counter(expected):
            raise ValueError("StaticTrace.Operations membership differs: " + layout["id"])
        if Counter(item["issue-code"] for item in trace["validations"]
                   if layout["id"] in item.get("layouts", [layout["id"]])) != Counter(validations):
            raise ValueError("StaticTrace.Validations membership differs: " + layout["id"])


def rejection_cases(documents, checked_copy, policy, builtin_documents, admit, unfrozen_ics=frozenset()):
    paths = [("static-trace",), ("static-trace", "operations"),
             *[("static-trace", "operations", 0, key)
               for key in ("operation-id", "sequence", "reason")],
             ("static-trace", "validations"),
             *[("static-trace", "validations", 0, key)
               for key in ("rule-id", "issue-code", "view-id")],
             *[("static-trace", field, 2, "layouts")
               for field in ("operations", "validations")]]
    return negative_controls(
        documents, paths, lambda sample: admit(sample, checked_copy, policy, builtin_documents),
        lambda original: original + 1 if isinstance(original, int) else "wrong-trace",
        unfrozen_ics, "static trace ", "Missing trace negative-control witness: ",
        "Unexpected trace rejection: ")


def negative_controls(documents, paths, admit, wrong_value, unfrozen_ics,
                      name_prefix, witness_message, rejection_message):
    """Mutate one catalog document per case without changing shared source facts."""
    rejected = []
    for field_path in paths:
        found = None
        for file, document in documents.items():
            if not file.startswith("catalog/"):
                continue
            for row_index, row in enumerate(document["routes"]):
                if row["ic"] in unfrozen_ics:
                    continue
                for profile_index, profile in enumerate(row["profiles"]):
                    original = profile
                    try:
                        for key in field_path:
                            original = original[key]
                    except (KeyError, IndexError):
                        continue
                    found = file, row_index, profile_index
                    break
                if found:
                    break
            if found:
                break
        if found is None:
            raise ValueError(witness_message + str(field_path))
        file, row_index, profile_index = found
        for mode in ("missing", "wrong", "extra"):
            sample = documents.copy()
            sample[file] = copy.deepcopy(documents[file])
            parent = sample[file]["routes"][row_index]["profiles"][profile_index]
            for key in field_path[:-1]:
                parent = parent[key]
            key = field_path[-1]
            original = parent[key]
            if mode == "missing":
                del parent[key]
            elif mode == "wrong":
                parent[key] = wrong_value(original)
            elif isinstance(original, list):
                parent[key] = original + [copy.deepcopy(original[0]) if original else "extra"]
            elif isinstance(original, dict):
                parent[key] = {**original, "unexpected": True}
            else:
                parent["unexpected-" + str(key)] = copy.deepcopy(original)
            name = name_prefix + ".".join(map(str, field_path)) + " " + mode
            try:
                admit(sample)
            except ValueError as error:
                if "Profile provenance differs from V2" not in str(error):
                    raise ValueError(rejection_message + str(error)) from error
                rejected.append(name)
            else:
                raise ValueError("Negative case accepted: " + name)
    return rejected
