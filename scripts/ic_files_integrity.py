# Copyright (c) 2026 MSP/FW3. All rights reserved.
"""Prove rule-scoped preservation against the existing V2 plan and access owners."""
from __future__ import annotations

import copy

if __package__:
    from . import ic_files_integrity_copies as ab_copies
else:
    import ic_files_integrity_copies as ab_copies


def require(ok, message):
    if not ok:
        raise ValueError(message)


def intersect(left, right):
    if left[0] != right[0]:
        return None
    start, end = max(left[1], right[1]), min(left[2], right[2])
    return (left[0], start, end) if start < end else None


def covered(target, ranges):
    cursor = target[1]
    for space, start, end in sorted(ranges):
        if space == target[0] and start <= cursor:
            cursor = max(cursor, end)
    return cursor >= target[2]


def addressed(endpoint, regions):
    space = endpoint['space']
    if 'region' in endpoint:
        region = regions[endpoint['region']]
        start = int(region['start'], 16) + int(endpoint.get('offset', '0x0'), 16)
        end = start + int(endpoint['length'], 16) if 'length' in endpoint else int(region['end'], 16)
    else:
        start, end = int(endpoint['start'], 16), int(endpoint['end'], 16)
    return space, start, end


def proof(checker, tree, file, binding, link, declaration):
    try:
        return _proof(checker, tree, file, binding, link, declaration)
    except (KeyError, StopIteration) as error:
        context = file + ':' + link['layout'] + ':' + link['plan']
        raise ValueError('Unproved built-in region/view or declaration: ' + str(error)
                         + ': preservation proof: ' + context) from error


def _proof(checker, tree, file, binding, link, declaration):
    """Return exact named input and processor provenance, or refuse unsupported proof."""
    context = file + ':' + link['layout'] + ':' + link['plan']
    fail = ': preservation proof: ' + context
    rule = tree.rules[binding['rule']]
    plan = next(p for p in rule['plans'] if p['id'] == link['plan'])
    layout = tree.layout(file, link['layout'])
    original = next((i for i in layout['integrity'] if i['id'] == declaration['id']), None)
    require(original is not None and original.get('kind') == 'unknown', 'Preservation requires unknown base fact' + fail)
    require(declaration.get('kind') == 'preserve' and declaration.get('reason'), 'Invalid preservation declaration' + fail)
    for key in ['read-locations', 'write-locations']:
        require(declaration.get(key, []) == original.get(key, []), 'Preservation location differs from base fact' + fail)
    if plan['kind'] == 'ctrlram-replace' and layout.get('bank-processing'):
        return bank_proof(checker, tree, file, binding, link, layout, plan, fail)
    if plan['kind'] == 'customized-merge':
        require(not layout.get('bank-processing') and not layout['checks']
                and all('run' not in i for i in layout['integrity'])
                and all(not plan[phase] for phase in ['pre', 'steps', 'post']),
                'Customized Merge must have no automatic writers or processors' + fail)
        require(plan['initial'] == {'kind': 'blank', 'fill': '0x0', 'length': {'extent': 'output'}}
                and layout['size'] == {'setting': 'requested-output-length'}
                and plan['uses-inputs'] == ['source']
                and plan['user-mappings'] == [{'input': 'source', 'root': 'output-image',
                    'overlap': 'reject', 'length-policy': 'exact', 'on-protected': 'warn'}],
                'Customized Merge must use logical fill and user mappings only' + fail)
        inventory = checker.reference_inventory()['generalMergeProfiles']
        for ic in binding['ic-refs']:
            require(ic in inventory, 'No same-route built-in profile' + fail)
            profile_id = inventory[ic].rsplit('/', 1)[-1][:-5]
            profiles = [p for p in checker.builtin_documents()
                        if isinstance(p, dict) and p.get('profileId') == profile_id]
            require(len(profiles) == 1, 'No same-route built-in profile' + fail)
            profile = profiles[0]
            require(profile['experience']['experienceId'] == plan['kind']
                    and not profile['operations'] and not profile['processorStages']
                    and not profile['validations']
                    and profile['spaces'] == [
                        {'spaceId': 'source-template', 'kind': 'input-artifact',
                         'slotId': 'source', 'instancePolicy': 'per-binding'},
                        {'spaceId': 'output-image', 'kind': 'output-image',
                         'capacity': {'kind': 'runtime-request'},
                         'initializer': {'kind': 'blank', 'fillByte': 0}}],
                    'Customized Merge built-in has automatic CRC or non-logical output' + fail)
        return ['source'], []
    profile_id = binding['id'].split('@', 1)[0]
    profiles = [p for p in checker.builtin_documents() if isinstance(p, dict) and p.get('profileId') == profile_id]
    require(len(profiles) == 1, 'No same-route built-in profile' + fail)
    profile = profiles[0]
    require(plan['kind'] == profile['experience']['experienceId'], 'Wrong built-in experience' + fail)
    targets = [(r['space'], int(r['start'], 16), int(r['end'], 16)) for r in declaration['write-locations']]
    if not targets:
        # These layouts do not declare header positions. Prove immutable input
        # provenance and FF initialization without inventing a CRC algorithm.
        require(plan['kind'] == 'standard-merge' and not profile['processorStages']
                and not plan['user-mappings']
                and layout.get('source-envelope', {}).get('kind', 'merge') == 'merge',
                'Empty header locations require the scoped Standard Merge copy proof' + fail)
        require(plan['settings'] == [{'id': 'vendor-footer', 'type': 'boolean', 'default': False}]
                and not plan['option-defaults'] and plan['post'] == [{
                    'kind': 'integrity', 'when': {
                        'fact': 'setting.vendor-footer', 'kind': 'equals', 'equals': True},
                    'run': 'vendor-footer-for-nt51951-ab-desay-1024k'}]
                and all(step['kind'] != 'integrity'
                        for phase in ['pre', 'steps'] for step in plan[phase]),
                'Standard Merge has an automatic integrity writer' + fail)
        return overlay_proof(layout, plan, declaration, fail)
    require(all(s == 'output-image' and 0 <= a < b for s, a, b in targets), 'Unsupported preservation address space' + fail)
    region_maps = list(checker.builtin_regions(profile, layout))
    require(region_maps, 'No fixed built-in map proof' + fail)
    checker.check_stage_contract(tree, profile, layout, tree.documents[file], file)
    expected_stage_ids = {s['processorStageId'] for s in profile['processorStages']}
    actual_stage_ids = {i['id'] for i in layout['integrity'] if 'run' in i
                        and tree.invocations[i['run']]['kind'] != 'vendor-footer'}
    require(actual_stage_ids == expected_stage_ids, 'Stages differ from built-in profile' + fail)
    sources, stages = set(), set()
    for regions in region_maps:
        ab_contract = plan['kind'] == 'ab-merge'
        if ab_contract:
            sources.update(ab_copies.audit(checker, tree, profile, layout, plan, regions,
                                          addressed, require, fail, file, binding))
        views = {v['viewId']: v for v in profile['views']}
        spaces = {s['spaceId']: s for s in profile['spaces']}
        outputs = [s for s in spaces.values() if s['kind'] == 'output-image']
        require(len(outputs) == 1 and outputs[0]['spaceId'] == 'output-image', 'Unsupported output space' + fail)
        initial = outputs[0]['initializer']
        coverage = []
        if initial['kind'] == 'clone':
            slot = initial['sourceSlotId']
            slot = 'reference-base' if slot == 'reference' else slot
            require(plan['initial']['kind'] == 'clone' and plan['initial'].get('input') == slot, 'Initializer differs from built-in profile' + fail)
            sources.add(slot)
            coverage.extend(targets)
        else:
            require(initial['kind'] == 'blank' and plan['initial']['kind'] == 'blank', 'Unsupported initializer' + fail)
        stage_map = {s['processorStageId']: s for s in profile['processorStages']}
        for operation in sorted(profile['operations'], key=lambda o: o['sequence']):
            kind = operation['kind']
            if kind == 'run-processor':
                stage = stage_map[operation['processorStageId']]
                require(stage['integrityDisposition'] == 'recalculate-and-write', 'Wrong stage integrityDisposition' + fail)
                ranges = [checker.builtin_view_range(views[v], regions) for v in stage['allowedWriteViewIds']]
                if any(intersect(t, r) for t in targets for r in ranges):
                    stages.add(stage['processorStageId'])
                    coverage.extend(ranges)
                continue
            require(kind in {'copy-range', 'transform-scalar'}, 'Unsupported built-in operation' + fail)
            target_id = operation.get('targetViewId', operation.get('viewId'))
            require(target_id in views, 'Unresolved built-in target view' + fail)
            selector = views[target_id]['selector']
            if selector.get('regionId') not in regions and selector.get('regionId') in profile['mapBinding'].get('optionalRegionIds', []):
                continue
            target = checker.builtin_view_range(views[target_id], regions)
            overlaps = [i for t in targets if (i := intersect(t, target))]
            if not overlaps:
                continue
            require(kind == 'copy-range', 'Header modified by non-copy operation' + fail)
            source = views[operation['sourceViewId']]
            space = spaces[source['spaceId']]
            if space['kind'] == 'input-artifact':
                sources.add(space['slotId'])
            else:
                require(ab_contract and space['kind'] == 'work-buffer', 'Header copy has no immutable input' + fail)
                source_range = checker.builtin_view_range(source, regions)
                imported = [s for s in profile['processorStages']
                            if any(covered(source_range, [checker.builtin_view_range(views[v], regions)])
                                   for v in s['allowedWriteViewIds'])]
                if imported:
                    require(all(s['integrityDisposition'] == 'recalculate-and-write' for s in imported),
                            'Wrong stage integrityDisposition' + fail)
                    stages.update(s['processorStageId'] for s in imported)
                else:
                    require(space['initializer']['kind'] == 'clone', 'Unproved AB workspace header' + fail)
                    # A clone is preservation only where no scalar mutates its source.
                    for previous in profile['operations']:
                        if previous['sequence'] >= operation['sequence'] or previous['kind'] != 'transform-scalar':
                            continue
                        modified = checker.builtin_view_range(views[previous['targetViewId']], regions)
                        parts = [(source_range[0], source_range[1] + r[1] - target[1],
                                  source_range[1] + r[2] - target[1]) for r in overlaps]
                        require(not any(intersect(part, modified) for part in parts),
                                'AB header clone is transformed' + fail)
                    sources.add(space['initializer']['sourceSlotId'])
            coverage.extend(overlaps)
        require(all(covered(t, coverage) for t in targets), 'Header has blank or unproved bytes' + fail)
        # Mapping permissions come from regionAccessRules, never from a region's
        # display access or a guessed protected prefix. Mappings copy input bytes.
        if plan['user-mappings']:
            allowed = {r['regionId'] for r in profile['regionAccessRules'] if r['access'] == 'explicit-range'}
            for mapping in plan['user-mappings']:
                require(set(mapping.get('allowed-regions', [])) == allowed, 'Mapping access differs from built-in policy' + fail)
                for name in allowed:
                    r = regions[name]
                    target = ('output-image', r['start'], r['start'] + r['length'])
                    if any(intersect(t, target) for t in targets):
                        sources.add(mapping['input'])
    # Audit the actual IC plan too: its copy/transform steps must not introduce a
    # different header writer. A stage must be present, not merely declared.
    actual_regions = {r['id']: r for r in layout['regions']}
    actual_stages = set()
    actual_coverage = list(targets) if plan["initial"]["kind"] == "clone" else []
    runs = {i['run']: i['id'] for i in layout['integrity'] if 'run' in i}
    for phase in ['pre', 'steps', 'post']:
        for step in plan[phase]:
            if step['kind'] == 'integrity':
                stage = runs.get(step['run'])
                if stage in stages:
                    require(not step.get('when'), 'Conditional processor execution lacks proof' + fail)
                    actual_stages.add(stage)
                    actual_coverage.extend(addressed(r, actual_regions) for r in tree.invocations[step['run']]['may-write'])
                continue
            if step['kind'] in {'copy', 'transform'}:
                endpoint = step.get('to', step.get('at'))
                require(endpoint is not None, 'Unresolved IC write' + fail)
                target = addressed(endpoint, actual_regions)
                if any(intersect(t, target) for t in targets):
                    require(step['kind'] == 'copy' and (step['from']['space'] in sources or plan['kind'] == 'ab-merge'), 'IC header has an unproved writer' + fail)
                    actual_coverage.append(target)
            else:
                require(step['kind'] in {'check-non-uniform', 'initialize'}, 'Unsupported IC step' + fail)
                if step['kind'] == 'initialize':
                    require(step['to'] != 'output-image', 'IC reinitializes header output' + fail)
    require(all(covered(t, actual_coverage) for t in targets), 'IC header has blank or unproved bytes' + fail)
    require(actual_stages == stages, 'Declared processor stage is not executed' + fail)
    require(sources, 'Header has no named immutable input' + fail)
    return sorted(sources), sorted(stages)


def overlay_proof(layout, plan, declaration, fail):
    """Prove immutable provenance, not CRC correctness, for the selected exclusive step or absolute/replace copies."""
    require(not layout['banks'] and not layout.get('bank-processing')
            and not layout['checks']
            and all(step['kind'] == 'check-non-uniform' for step in plan['pre'])
            and plan['initial']['kind'] == 'blank' and int(plan['initial']['fill'], 16) == 0xFF
            and plan['initial']['length'] == {'inputs': 'longest'},
            'IC header has an unproved writer' + fail)
    require(bool(plan['steps']), 'IC header has blank or unproved bytes' + fail)
    step = plan['steps'][0]
    root = plan['initial']['root']
    seed = plan['initial']['input']
    overlay = step['kind'] == 'overlay'
    regions = {r['id']: r for r in layout['regions']}
    inputs = {i['id']: i for i in layout['inputs']}
    length = int(layout['size'], 16)
    require(addressed({'space': 'output-image', 'region': root}, regions) == ('output-image', 0, length)
            and inputs[seed]['required'],
            'IC header has blank or unproved bytes' + fail)
    base_count = 1 if overlay else next((i for i, item in enumerate(plan['steps'])
                                       if item.get('overlap') != 'reject'), len(plan['steps']))
    cursor = 0
    for item in plan['steps'][:base_count]:
        target = item.get('to', {})
        require(not item.get('when') and not item.get('from-fields') and item['overlap'] == 'reject'
                and set(target) == {'space', 'region'} and target['space'] == 'output-image'
                and (item['kind'] == 'overlay' and target['region'] == root
                     or item['kind'] == 'copy' and item['from'] == {'space': seed, 'region': target['region']}),
                'IC header has an unproved writer' + fail)
        _, start, end = addressed(target, regions)
        require(start == cursor and end <= length, 'IC header has an unproved writer' + fail)
        cursor = end
    require(cursor == length, 'IC header has an unproved writer' + fail)
    copies = plan['steps'][base_count:]
    sources = []
    base_sources = step['from'] if overlay else [{'space': seed}]
    for source in base_sources:
        slot = source['space']
        require(slot in inputs and slot in plan['uses-inputs']
                and not isinstance(inputs[slot]['too-short'], dict), 'IC header has an unproved writer' + fail)
        declared = inputs[slot]
        minimum = min(int(size, 16) for size in declared['sizes']) if declared.get('sizes') else int(declared['min-length'], 16)
        _, start, end = addressed(source, regions) if 'region' in source else (slot, 0, minimum)
        require(0 <= start < end <= minimum and ('region' not in source or end <= length),
                'IC header has an unproved writer' + fail)
        sources.append(slot)
    require(sum(source == {'space': seed} for source in base_sources) == 1,
            'IC header has blank or unproved bytes' + fail)
    for step in copies:
        source, target = step.get('from', {}), step.get('to', {})
        slot = source.get('space')
        declared = inputs.get(slot, {})
        terms = step.get('when', [])
        terms = terms if isinstance(terms, list) else [terms]
        require(step['kind'] == 'copy' and step.get('overlap') == 'replace-existing'
                and (not terms if declared.get('required') else declared.get('count', {}).get('min') == 0
                     and any(term == {'fact': slot, 'kind': 'present'} for term in terms))
                and slot in plan['uses-inputs'] and not isinstance(declared.get('too-short'), dict)
                and all((term.get('kind') == 'present' and term.get('fact') == slot)
                        or (term.get('kind') == 'equals' and term.get('fact') != slot) for term in terms)
                and target.get('space') == 'output-image', 'IC header has an unproved writer' + fail)
        minimum = min(int(size, 16) for size in declared['sizes']) if declared.get('sizes') else int(declared['min-length'], 16)
        _, start, end = addressed(source, regions)
        destination = addressed(target, regions)
        require(0 <= start < end <= minimum and 0 <= destination[1] < destination[2] <= length
                and end - start == destination[2] - destination[1]
                and not any(intersect(destination, addressed(location, regions))
                            for location in declaration.get('read-locations', []) + declaration.get('write-locations', [])),
                'IC header has an unproved writer' + fail)
        sources.append(slot)
    require(sorted(set(sources)) == sorted(declaration['sources']), 'IC header has an unproved writer' + fail)
    return sorted(set(sources)), []


def effective_layout(checker, tree, file, binding, link):
    layout = tree.layout(file, link['layout'])
    require(all(i.get('kind') != 'preserve' for i in layout['integrity']), 'Preservation requires a rule/layout/plan binding')
    declarations = list(link.get('integrity', []))
    rule = tree.rules[binding['rule']]
    for declaration in rule.get('integrity', []) if set(binding['ic-refs']) <= set(rule['ic-refs']) else []:
        original = next((i for i in layout['integrity'] if i['id'] == declaration['id']), None)
        require(original is not None, 'Dangling rule preservation fact')
        declarations.append(dict(declaration,
            **{key: copy.deepcopy(original.get(key, []))
               for key in ['read-locations', 'write-locations']}))
    shared = tree.documents[file].get('binding-integrity')
    if shared:
        targets = {target['id']: target for target in shared['bindings']}
        require(len(targets) == len(shared['bindings']), 'Duplicate preservation binding')
        require(set(targets) <= {b['id'] for b in tree.documents[file]['rules']},
                'Dangling preservation binding')
        if binding['id'] in targets:
            declarations.append(dict(shared['integrity'],
                                     **{'processor-stages': targets[binding['id']]['processor-stages']}))
    seen = set()
    for declaration in declarations:
        require(declaration['id'] not in seen, 'Duplicate preservation declaration')
        seen.add(declaration['id'])
        sources, stages = proof(checker, tree, file, binding, link, declaration)
        # Shared rules inherit execution provenance from the existing layout /
        # bank bindings, just as they inherit the unknown fact's locations.
        if 'processor-stages' not in declaration:
            declaration['processor-stages'] = stages
        require(declaration['sources'] == sources, 'Preservation sources differ from built-in plan')
        require(declaration['processor-stages'] == stages, 'Preservation stages differ from built-in plan')
    if not declarations:
        return layout
    result = copy.deepcopy(layout)
    replacements = {i['id']: i for i in declarations}
    result['integrity'] = [copy.deepcopy(replacements.get(i['id'], i)) for i in layout['integrity']]
    return result


def check_bank_rebases(checker, tree, file, binding, link, layout, fail):
    """Read the same V2 relocation/finalizer fields as the bank reference compiler."""
    routes = [
        route
        for path, document in tree.documents.items()
        if path.startswith("catalog/")
        for route in document["routes"]
        if any(
            selection["file"] == file
            and selection["binding"] == binding["id"]
            and selection["layout"] == link["layout"]
            and selection["plan"] == link["plan"]
            for selection in route["selections"]
        )
    ]
    require(routes, "No same-route built-in AB rebase authority" + fail)
    profiles = {
        p["profileId"]: p
        for p in checker.builtin_documents()
        if isinstance(p, dict) and "profileId" in p
    }
    actual_regions = {r["id"]: r for r in layout["regions"]}
    actual = sorted(
        (
            bank["bank"],
            addressed(rebase["stored-at"], actual_regions),
            int(rebase["image-base"], 16),
            int(rebase["local-base"], 16),
            rebase["restore"],
        )
        for bank in layout["bank-processing"]
        for rebase in bank["address-rebases"]
    )
    for route in routes:
        owners = [
            profiles[p["profile-id"]]
            for p in route["profiles"]
            if profiles[p["profile-id"]]["experience"]["experienceId"] == "ab-merge"
        ]
        require(owners, "No same-route built-in AB rebase authority" + fail)
        for profile in owners:
            require(
                route["map-variant"] in profile["mapBinding"]["mapIds"],
                "No same-map built-in AB rebase authority" + fail,
            )
            selected = dict(
                profile,
                mapBinding=dict(profile["mapBinding"], mapIds=[route["map-variant"]]),
            )
            views = {v["viewId"]: v for v in profile["views"]}
            for regions in checker.builtin_regions(selected, layout):
                image_base = regions["b-bank"]["start"]
                local_base = regions["a-bank"]["start"]
                expected = []
                for operation in profile["operations"]:
                    if operation["kind"] != "transform-scalar":
                        continue
                    _, start, end = checker.builtin_view_range(
                        views[operation["targetViewId"]], regions
                    )
                    expected.append(
                        (
                            "b-bank",
                            ("output-image", start + image_base, end + image_base),
                            image_base,
                            local_base,
                            True,
                        )
                    )
                # V2 partial AB takes the first two finalizer writes as the
                # non-restoring header address fields; CRC is not a rebase.
                for stage in profile["processorStages"]:
                    for view in stage["allowedWriteViewIds"][:2]:
                        _, start, end = checker.builtin_view_range(views[view], regions)
                        expected.append(
                            (
                                "b-bank",
                                ("output-image", start, end),
                                image_base,
                                local_base,
                                False,
                            )
                        )
                require(
                    actual == sorted(expected),
                    "AB address rebases differ from built-in plan" + fail,
                )


def bank_proof(checker, tree, file, binding, link, layout, plan, fail):
    """Follow the same local bindings and finalizer used by the shared bank compiler."""
    require(plan['initial'] == {'kind': 'clone', 'input': 'reference-base',
                              'length': {'extent': 'output'}}
            and not plan['user-mappings'] and not plan['steps'], 'Unsupported AB reference initializer or writers' + fail)
    banks = layout['bank-processing']
    require(sorted(b['bank'] for b in banks) == ['a-bank', 'b-bank'],
            'Missing unique A/B bank processing' + fail)
    check_bank_rebases(checker, tree, file, binding, link, layout, fail)
    bindings = {b['id']: b for b in tree.documents[file]['rules']}
    stages = set()
    for bank in banks:
        local_binding = bindings[bank['rule']]
        require(set(binding['ic-refs']) <= set(local_binding['ic-refs']),
                'AB bank-local IC differs' + fail)
        require(local_binding['plan-bindings'], 'Missing local plan' + fail)
        for local_link in local_binding['plan-bindings']:
            local = tree.layout(file, local_link['layout'])
            require(not local.get('bank-processing'),
                    'Recursive or unsupported local bank plan' + fail)
            effective = effective_layout(checker, tree, file, local_binding, local_link)
            require(all(i.get('kind') != 'unknown' for i in effective['integrity']),
                    'Unproved local bank integrity' + fail)
            local_stages = {s for i in effective['integrity'] for s in i.get('processor-stages', [])}
            require(local_stages, 'Missing local bank processor provenance' + fail)
            stages.update(local_stages)
    finalizers = [b['finalize'] for b in banks if b.get('finalize')]
    if not finalizers:
        require(all(r['restore'] for b in banks for r in b['address-rebases']),
                'Non-restoring B relocation requires its finalizer' + fail)
        require(not plan['pre'] and not plan['post'], 'Unexpected Perfect AB outer writer' + fail)
    else:
        require(len(finalizers) == 1 and banks[1].get('finalize') == finalizers[0],
                'Finalizer must belong to B' + fail)
        selections = {w['equals'] for variant in binding['variants'] for case in variant['cases']
                      if case['use'] == link['layout']
                      for w in (case['when'] if isinstance(case['when'], list) else [case['when']])
                      if w['fact'] == 'setting.banks' and w['kind'] == 'equals'}
        require(bool(plan['post']) == bool(selections & {'b', 'both'}),
                'B finalizer imports do not match declared bank selection' + fail)
        require(len(plan['pre']) == 1 and plan['pre'][0] == {
            'kind': 'initialize', 'to': 'ab-combiner-work',
            'initial': {'kind': 'blank', 'fill': '0x0',
                        'length': {'extent': 'ab-combiner-work-length'}}},
                'Unsupported AB finalizer workspace initializer' + fail)
        run = tree.invocations[finalizers[0]]
        stage = next(i for i in layout['integrity'] if i.get('run') == finalizers[0])
        profiles = [p for p in checker.builtin_documents() if isinstance(p, dict)
                    and any(s['processorStageId'] == stage['id']
                            and s['invocationProfileId'] == run['invocation']
                            for s in p.get('processorStages', []))
                    and p.get('experience', {}).get('experienceId') == 'ab-merge']
        require(profiles, 'No built-in B finalizer provenance' + fail)
        # Stage ranges stay owned by the existing V2 contract checker, including
        # workspace addresses. Only its three declared imports reach the output.
        matching = [p for p in profiles if any(
            image['mapId'] in p['mapBinding']['mapIds']
            and image['applicability']['capacityBytes'] == int(layout['size'], 16)
            for family in checker.builtin_documents() if isinstance(family, dict)
            and family.get('familyId') == p['mapBinding']['familyId']
            for image in family.get('imageMaps', []))]
        require(matching, 'No same-capacity B finalizer provenance' + fail)
        for profile in matching:
            finalizer_stage = next(s for s in profile['processorStages'] if s['processorStageId'] == stage['id'])
            require(finalizer_stage['integrityDisposition'] == 'recalculate-and-write',
                    'Wrong B finalizer integrityDisposition' + fail)
            checker.check_stage_contract(tree, profile, layout, tree.documents[file], file, {stage['id']})
        if plan['post']:
            regions = {r['id']: r for r in layout['regions']}
            writes = sorted(addressed(r, regions) for r in run['may-write'])
            imports = plan['post']
            require(len(imports) == len(writes) and all(s['kind'] == 'copy'
                    and s.get('overlap') == 'replace-existing' and not s.get('when')
                    for s in imports), 'B finalizer import contract differs' + fail)
            require(sorted(addressed(s['from'], regions) for s in imports) == writes
                    and all(addressed(s['to'], regions)
                            == ('output-image', *addressed(s['from'], regions)[1:])
                            for s in imports),
                    'B finalizer import ranges differ' + fail)
            stages.add(stage['id'])
    return ['reference-base'], sorted(stages)
