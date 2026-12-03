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
    profile_id = binding['id'].split('@', 1)[0]
    profiles = [p for p in checker.builtin_documents() if isinstance(p, dict) and p.get('profileId') == profile_id]
    require(len(profiles) == 1, 'No same-route built-in profile' + fail)
    profile = profiles[0]
    layout = tree.layout(file, link['layout'])
    plan = next(p for p in tree.rules[binding['rule']]['plans'] if p['id'] == link['plan'])
    require(plan['kind'] == profile['experience']['experienceId'], 'Wrong built-in experience' + fail)
    original = next((i for i in layout['integrity'] if i['id'] == declaration['id']), None)
    require(original is not None and original.get('kind') == 'unknown', 'Preservation requires unknown base fact' + fail)
    require(declaration.get('kind') == 'preserve' and declaration.get('reason'), 'Invalid preservation declaration' + fail)
    for key in ['read-locations', 'write-locations']:
        require(declaration.get(key, []) == original.get(key, []), 'Preservation location differs from base fact' + fail)
    targets = [(r['space'], int(r['start'], 16), int(r['end'], 16)) for r in declaration['write-locations']]
    require(targets, 'No declared header locations' + fail)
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


def effective_layout(checker, tree, file, binding, link):
    layout = tree.layout(file, link['layout'])
    require(all(i.get('kind') != 'preserve' for i in layout['integrity']), 'Preservation requires a rule/layout/plan binding')
    declarations = list(link.get('integrity', []))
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
        require(declaration['sources'] == sources, 'Preservation sources differ from built-in plan')
        require(declaration['processor-stages'] == stages, 'Preservation stages differ from built-in plan')
    if not declarations:
        return layout
    result = copy.deepcopy(layout)
    replacements = {i['id']: i for i in declarations}
    result['integrity'] = [copy.deepcopy(replacements.get(i['id'], i)) for i in layout['integrity']]
    return result
