# Copyright (c) 2026 MSP/FW3. All rights reserved.
"""Audit AB preservation copies against the existing V2 operation declarations."""
from __future__ import annotations


def audit(checker, tree, profile, layout, plan, regions, addressed, require, fail, file, binding):
    """Compare declarations only; do not execute or re-plan firmware operations."""
    # Preserve the existing bank owner and its diagnostic context before comparison.
    checker.check_bank_instances(layout, plan, file + ':' + layout['id'])
    views = {v['viewId']: v for v in profile['views']}
    spaces = {s['spaceId']: s for s in profile['spaces']}
    actual_regions = {r['id']: r for r in layout['regions']}
    runs = {i['id']: i['run'] for i in layout['integrity'] if 'run' in i}
    expected = sorted(profile['operations'], key=lambda o: o['sequence'])
    actual = [s for phase in ['pre', 'steps', 'post'] for s in plan[phase]
              if s['kind'] not in {'initialize', 'check-non-uniform'}]
    # Both format bindings share this declaration, even when LDC is not selected.
    # This allowance audits declarations only; it grants no publication authority.
    if (len(expected) == 10 and len(actual) == 15 and file == 'ic/nt51951.yaml'
            and binding['id'] in {'nt51951-ab-merge@nt51951-ab-merge-1024k',
                                  'nt51951-ab-merge@nt51951-ab-merge-1024k@format=desay'}
            and any(row.get('routeId') ==
                    'route-7-nt51951-8-ab-merge-13-selector-free-22-nt51951-ab-merge-1024k'
                    and any(selection['file'] == file and selection['binding'] == binding['id']
                            and selection['rule'] == binding['rule']
                            and selection['layout'] == layout['id']
                            and selection['plan'] == plan['id'] for selection in row['selections'])
                    for row in tree.routes['routes'])):
        # Exact positions put the same-address pastes after TP overlays and before bank transport.
        present = {'fact': 'ldc-input', 'kind': 'present'}
        for index, (region, count, start, end) in enumerate([
                ('ldc-1ic-lsgn', 1, 0x41000, 0x42000),
                ('ldc-1ic-main', 1, 0x43000, 0x5E000),
                ('ldc-2ic-main', 2, 0x41000, 0x5E000),
                ('ldc-bk-main', None, 0xC0000, 0xD8000),
                ('ldc-bk-lsgn', None, 0xDF000, 0xE1000)], start=4):
            step = actual[index]
            require(step == {
                'kind': 'copy', 'id': 'copy-' + region,
                'when': present if count is None else [
                    present, {'fact': 'tp-ic-count', 'kind': 'equals', 'equals': count}],
                'overlap': 'replace-existing',
                'from': {'space': 'ldc-input', 'region': region},
                'to': {'space': 'output-image', 'region': region},
            }, 'AB LDC copy declaration or order differs' + fail)
            require(addressed(step['from'], actual_regions) == ('ldc-input', start, end)
                    and addressed(step['to'], actual_regions) == ('output-image', start, end),
                    'AB LDC copy boundaries differ' + fail)
        actual = actual[:4] + actual[9:]
    require(len(actual) == len(expected), 'AB operation count differs from built-in plan' + fail)
    require(not any(s['kind'] == 'initialize' for phase in ['steps', 'post'] for s in plan[phase]),
            'AB workspace initialized after pre phase' + fail)
    sources = set()
    for space in spaces.values():
        if space['kind'] != 'work-buffer':
            continue
        initializers = [s for phase in ['pre', 'steps', 'post'] for s in plan[phase]
                        if s['kind'] == 'initialize' and s['to'] == space['spaceId']]
        require(len(initializers) == 1, 'AB workspace initializer missing or duplicated' + fail)
        initial, actual_initial = space['initializer'], initializers[0]['initial']
        require(initial['kind'] == actual_initial['kind'], 'AB workspace initializer differs' + fail)
        if initial['kind'] == 'clone':
            require(initial['sourceSlotId'] == actual_initial.get('input'), 'AB workspace source differs' + fail)
            require(initial['sourceSlotId'] in {s['slotId'] for s in profile['inputSlots']},
                    'AB workspace has no named immutable input' + fail)
            sources.add(initial['sourceSlotId'])
        else:
            require(initial['kind'] == 'blank' and int(actual_initial['fill'], 16) == initial['fillByte'],
                    'AB workspace fill differs' + fail)
    for index, operation in enumerate(expected):
        step = actual[index]
        require(step.get('id') == operation['operationId'], 'AB operation order differs' + fail)
        kind = operation['kind']
        if kind == 'run-processor':
            require(step['kind'] == 'integrity' and not step.get('when')
                    and step['run'] == runs[operation['processorStageId']], 'AB stage execution differs' + fail)
            continue
        require(kind in {'copy-range', 'transform-scalar'}, 'Unsupported AB operation' + fail)
        require(step['kind'] == ('copy' if kind == 'copy-range' else 'transform'), 'AB writer kind differs' + fail)
        source, target = views[operation['sourceViewId']], views[operation['targetViewId']]
        require(addressed(step['from'], actual_regions) == checker.builtin_view_range(source, regions)
                and addressed(step['to'], actual_regions) == checker.builtin_view_range(target, regions),
                'AB copy/transform boundaries or source differ from built-in plan' + fail)
        require(step.get('overlap') == operation['overlapPolicy'], 'AB overlap differs' + fail)
        if step.get('when'):
            require(kind == 'copy-range' and spaces[source['spaceId']]['kind'] == 'input-artifact'
                    and step['when'] == {'fact': spaces[source['spaceId']]['slotId'], 'kind': 'present'},
                    'Unsupported conditional AB writer' + fail)
        if kind == 'copy-range' and spaces[source['spaceId']]['kind'] == 'input-artifact':
            sources.add(spaces[source['spaceId']]['slotId'])
        if kind == 'transform-scalar':
            addend = operation['addend']
            require(operation['widthBytes'] == 4 and operation['byteOrder'] == 'little'
                    and operation['valueInterpretation'] == 'unsigned' and operation['overflowPolicy'] == 'reject'
                    and step['encoding'] == 'u32le' and addend['kind'] == 'region-instance-delta',
                    'Unsupported AB relocation contract' + fail)
            source = step['addend-source']
            require(source['source-region-instance'] == addend['sourceRegionInstanceId']
                    and source['target-region-instance'] == addend['targetRegionInstanceId'],
                    'AB relocation identity differs' + fail)
    return sources


REFERENCE_AB_RULE = 'ab-merge.nt51950'
REFERENCE_AB_FILE = 'ic/nt51950.yaml'
REFERENCE_AB_LAYOUT = 'nt51950-ab-merge-512k-ab-merge-banks'
REFERENCE_AB_PLAN = 'ab-merge-for-nt51950-ab-merge-512k-ab-merge-banks'
HEADER_OFFSETS = (0x100, 0x110, 0x130)


def _shape(plan):
    """Step order, kinds, ids, overlaps, conditions, encodings, relocation sources and extents; no addresses or processor names."""
    rows = []
    for phase in ['pre', 'steps', 'post']:
        for step in plan[phase]:
            row = {key: step[key] for key in ('kind', 'overlap', 'encoding', 'addend-source', 'when') if key in step}
            if step['kind'] == 'integrity':
                row['id'] = 'processor'
            else:
                row['id'] = step.get('id', step.get('to'))
            if step['kind'] == 'initialize':
                row['initial'] = {k: v for k, v in step['initial'].items() if k != 'length'}
            for side in ('from', 'to'):
                if side in step:
                    row[side] = step[side]
            rows.append((phase, row))
    return rows


def audit_without_v2(checker, tree, layout, plan, declaration, targets, addressed, require, fail):
    """Prove an AB plan of an IC without V2 data against the audited NT51950 512 KiB AB plan.

    The step order, kinds, overlaps, relocation source, workspaces and import regions must equal the reference.
    Header locations must be exactly the three TP-only imports into the B bank TP code region.
    Geometry is owned by the layout and checked by the compiler; no CRC algorithm is claimed."""
    checker.check_bank_instances(layout, plan, layout['id'])
    reference = next(p for p in tree.rules[REFERENCE_AB_RULE]['plans'] if p['id'] == REFERENCE_AB_PLAN)
    # A broken reference reports its own diagnostic instead of a difference in this plan.
    checker.check_bank_instances(tree.layout(REFERENCE_AB_FILE, REFERENCE_AB_LAYOUT), reference,
                                 REFERENCE_AB_FILE + ':' + REFERENCE_AB_LAYOUT)
    require(plan['kind'] == 'ab-merge' and plan['initial']['kind'] == 'blank'
            and plan['initial']['input'] == 'dp-ab-input' and plan['initial']['root'] == 'ab-image'
            and plan['uses-inputs'] == ['dp-ab-input', 'tp-a-input', 'tp-b-input']
            and not plan['user-mappings'] and not plan['settings'] and not plan['post'],
            'AB plan of an IC without V2 data differs from the audited plan' + fail)
    expected = _shape(reference)
    actual = _shape(plan)
    require(actual == expected,
            'AB steps of an IC without V2 data differ from the audited plan' + fail)
    actual_regions = {r['id']: r for r in layout['regions']}
    tp_code = actual_regions[next(b['tp-code-region'] for b in layout['banks'] if b['id'] == 'b-bank')]
    tp_start = int(tp_code['start'], 16)
    expected_targets = [('output-image', tp_start + offset, tp_start + offset + 4) for offset in HEADER_OFFSETS]
    require(sorted(targets) == expected_targets,
            'AB header locations are not the three B TP code header words' + fail)
    imports = [addressed(s['to'], actual_regions) for s in plan['steps'] if s.get('id', '').startswith('import-postbuild-b-')]
    require(sorted(imports) == expected_targets, 'AB imports differ from the header locations' + fail)
    runs = [s['run'] for s in plan['steps'] if s['kind'] == 'integrity']
    require(len(runs) == 1, 'AB plan must run exactly one processor' + fail)
    writes = [addressed(r, actual_regions) for r in tree.invocations[runs[0]]['may-write']]
    require(len(writes) == 3 and all(w[0] == 'ab-combiner-work' for w in writes),
            'AB processor may write outside the three header words' + fail)
    stage = next(i['id'] for i in layout['integrity'] if i.get('run') == runs[0])
    return ['dp-ab-input', 'tp-a-input', 'tp-b-input'], [stage]
