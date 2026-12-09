#!/usr/bin/env python3
"""Build the complete F4C IAM v5 Identity Center template from its baseline."""

from __future__ import annotations

import argparse
import copy
import difflib
import json
import re
import sys
from pathlib import Path
from typing import Any

import yaml


ACCOUNT = "549509005555"
REGION = "us-east-1"
STACK = "improved-train-runtime-identity-dev"
EXEC_ROLE_NAME = "improved-train-runtime-identity-dev-cfn-execution"
RUNTIME_ROLE_NAME = "improved-train-builds-runtime-dev"
RUNTIME_POLICY_NAME = "improved-train-builds-runtime-dev"
TAGS = {"Project": "improved-train", "Environment": "dev", "Workload": "build-intelligence"}
CRL_TAGS = {**TAGS, "Name": "improved-train-build-intel-dev-crl"}
CHANGESETS = [
    "f4c-runtime-identity-dev-initial",
    "f4c-runtime-identity-dev-enable",
    "f4c-runtime-identity-dev-disable",
    "f4c-runtime-identity-dev-rollback",
]
RESOURCE_TYPES = [
    "AWS::IAM::Role",
    "AWS::RolesAnywhere::TrustAnchor",
    "AWS::RolesAnywhere::Profile",
]
ORIGINAL_RESOURCES = {
    "ProvisionerPermissionSet",
    "DataTesterPermissionSet",
    "ProvisionerAssignment",
    "DataTesterAssignment",
}


class Intrinsic:
    def __init__(self, tag: str, value: Any):
        self.tag = tag
        self.value = value


class CloudFormationLoader(yaml.SafeLoader):
    pass


class CloudFormationDumper(yaml.SafeDumper):
    def ignore_aliases(self, data: Any) -> bool:
        return True


def _construct_intrinsic(loader: CloudFormationLoader, tag_suffix: str, node: yaml.Node) -> Intrinsic:
    tag = "!" + tag_suffix
    if isinstance(node, yaml.ScalarNode):
        value = loader.construct_scalar(node)
    elif isinstance(node, yaml.SequenceNode):
        value = loader.construct_sequence(node, deep=True)
    else:
        value = loader.construct_mapping(node, deep=True)
    return Intrinsic(tag, value)


def _represent_intrinsic(dumper: CloudFormationDumper, value: Intrinsic) -> yaml.Node:
    if isinstance(value.value, list):
        return dumper.represent_sequence(value.tag, value.value)
    if isinstance(value.value, dict):
        return dumper.represent_mapping(value.tag, value.value)
    return dumper.represent_scalar(value.tag, str(value.value))


CloudFormationLoader.add_multi_constructor("!", _construct_intrinsic)
CloudFormationDumper.add_representer(Intrinsic, _represent_intrinsic)


def fail(message: str) -> None:
    raise SystemExit(f"ERROR: {message}")


def arn(service: str, resource: str) -> str:
    return f"arn:aws:{service}:{REGION}:{ACCOUNT}:{resource}"


def iam_arn(resource: str) -> str:
    return f"arn:aws:iam::{ACCOUNT}:{resource}"


def ra_arns(kind: str) -> str:
    return arn("rolesanywhere", f"{kind}/*")


def stmt(sid: str, actions: str | list[str], resources: str | list[str], condition: dict | None = None) -> dict:
    value = {"Sid": sid, "Effect": "Allow", "Action": actions, "Resource": resources}
    if condition:
        value["Condition"] = condition
    return value


def role_tag_request_condition(*, include_tagkeys: bool = True) -> dict:
    condition: dict[str, Any] = {
        "StringEquals": {f"aws:RequestTag/{key}": value for key, value in TAGS.items()},
    }
    if include_tagkeys:
        condition["ForAllValues:StringEquals"] = {"aws:TagKeys": list(TAGS)}
        condition["Null"] = {"aws:TagKeys": "false"}
    return condition


def tagged_resource_condition() -> dict:
    return {"StringEquals": {f"aws:ResourceTag/{key}": value for key, value in TAGS.items()}}


def tagged_crl_condition() -> dict:
    return {"StringEquals": {f"aws:ResourceTag/{key}": value for key, value in CRL_TAGS.items()}}


def build_provisioner_delta() -> list[dict]:
    stack_arn = arn("cloudformation", f"stack/{STACK}/*")
    execution_role_arn = iam_arn(f"role/{EXEC_ROLE_NAME}")
    runtime_role_arn = iam_arn(f"role/{RUNTIME_ROLE_NAME}")
    runtime_policy_arn = iam_arn(f"policy/{RUNTIME_POLICY_NAME}")
    region = {"StringEquals": {"aws:RequestedRegion": REGION}}
    tagged = tagged_resource_condition()
    tag_keys = list(TAGS)
    delta = [
        stmt(
            "F4C5CreateRuntimeChangeSet",
            "cloudformation:CreateChangeSet",
            stack_arn,
            {
                "StringEquals": {"cloudformation:ChangeSetName": CHANGESETS},
                "ArnEquals": {"cloudformation:RoleArn": execution_role_arn},
                "ForAllValues:StringEquals": {"cloudformation:ResourceTypes": RESOURCE_TYPES},
                "Null": {"cloudformation:ResourceTypes": "false"},
            },
        ),
        stmt(
            "F4C5ExecuteOrDeleteReservedChangeSets",
            ["cloudformation:ExecuteChangeSet", "cloudformation:DeleteChangeSet"],
            stack_arn,
            {"StringEquals": {"cloudformation:ChangeSetName": CHANGESETS}},
        ),
        stmt(
            "F4C5DescribeReservedChangeSets",
            "cloudformation:DescribeChangeSet",
            stack_arn,
            {"StringEquals": {"cloudformation:ChangeSetName": CHANGESETS}},
        ),
        stmt("F4C5ListRuntimeChangeSets", "cloudformation:ListChangeSets", stack_arn),
        stmt(
            "F4C5ReadRuntimeStack",
            [
                "cloudformation:DescribeStacks",
                "cloudformation:DescribeStackEvents",
                "cloudformation:DescribeStackResource",
                "cloudformation:DescribeStackResources",
                "cloudformation:ListStackResources",
                "cloudformation:GetTemplate",
            ],
            stack_arn,
        ),
        stmt(
            "F4C5ContinueRuntimeRollback",
            "cloudformation:ContinueUpdateRollback",
            stack_arn,
            {"ArnEquals": {"cloudformation:RoleArn": execution_role_arn}},
        ),
        stmt("F4C5CancelRuntimeStackUpdate", "cloudformation:CancelUpdateStack", stack_arn),
        stmt(
            "F4C5PassOnlyRuntimeExecutionRole",
            "iam:PassRole",
            execution_role_arn,
            {"StringEquals": {"iam:PassedToService": "cloudformation.amazonaws.com"}},
        ),
        stmt(
            "F4C5InspectF4CRoles",
            "iam:GetRole",
            [
                execution_role_arn,
                runtime_role_arn,
                iam_arn("role/aws-service-role/rolesanywhere.amazonaws.com/AWSServiceRoleForRolesAnywhere"),
            ],
        ),
        stmt(
            "F4C5InspectRuntimeRolePolicies",
            ["iam:ListAttachedRolePolicies", "iam:ListRolePolicies", "iam:GetRolePolicy"],
            [execution_role_arn, runtime_role_arn],
        ),
        stmt(
            "F4C5SimulateF4CRoles",
            ["iam:GetContextKeysForPrincipalPolicy", "iam:SimulatePrincipalPolicy"],
            [execution_role_arn, runtime_role_arn],
        ),
        stmt(
            "F4C5SimulateCandidatePolicies",
            ["iam:GetContextKeysForCustomPolicy", "iam:SimulateCustomPolicy"],
            "*",
        ),
        stmt("F4C5ValidatePoliciesWithAccessAnalyzer", "access-analyzer:ValidatePolicy", "*", region),
        stmt(
            "F4C5ReadTaggedTrustAnchor",
            "rolesanywhere:GetTrustAnchor",
            ra_arns("trust-anchor"),
            tagged,
        ),
        stmt("F4C5ReadTaggedProfile", "rolesanywhere:GetProfile", ra_arns("profile"), tagged),
        stmt("F4C5ReadTaggedCrl", "rolesanywhere:GetCrl", ra_arns("crl"), tagged_crl_condition()),
        stmt(
            "F4C5ListRolesAnywhereMetadataInRegion",
            ["rolesanywhere:ListTrustAnchors", "rolesanywhere:ListProfiles", "rolesanywhere:ListCrls", "rolesanywhere:ListTagsForResource"],
            "*",
            region,
        ),
        # ImportCrl has no resource ARN or trust-anchor condition in AWS's auth model.
        # Region and required project tags are the strongest IAM request constraints.
        stmt(
            "F4C5ImportTaggedCrlInRegion",
            "rolesanywhere:ImportCrl",
            "*",
            {
                "StringEquals": {
                    "aws:RequestedRegion": REGION,
                    **{f"aws:RequestTag/{key}": value for key, value in CRL_TAGS.items()},
                },
                "ForAllValues:StringEquals": {"aws:TagKeys": list(CRL_TAGS)},
                "Null": {"aws:TagKeys": "false"},
            },
        ),
        stmt(
            "F4C5ManageTaggedCrl",
            [
                "rolesanywhere:UpdateCrl",
                "rolesanywhere:EnableCrl",
                "rolesanywhere:DisableCrl",
                "rolesanywhere:DeleteCrl",
            ],
            ra_arns("crl"),
            tagged_crl_condition(),
        ),
    ]
    return delta


def build_execution_role(exec_role_arn: str) -> dict:
    stack_source = arn("cloudformation", f"stack/{STACK}/*")
    runtime_role = iam_arn(f"role/{RUNTIME_ROLE_NAME}")
    runtime_policy = iam_arn(f"policy/{RUNTIME_POLICY_NAME}")
    role_tag_condition = role_tag_request_condition()
    existing_tag_condition = tagged_resource_condition()
    existing_tag_condition["StringEqualsIfExists"] = {
        f"aws:RequestTag/{key}": value for key, value in TAGS.items()
    }
    existing_tag_condition["ForAllValues:StringEquals"] = {"aws:TagKeys": list(TAGS)}
    existing_tag_condition["Null"] = {"aws:TagKeys": "false"}
    nonidentity_untag = {
        **tagged_resource_condition(),
        "ForAllValues:StringNotEquals": {"aws:TagKeys": list(TAGS)},
        "Null": {"aws:TagKeys": "false"},
    }
    trust_policy = {
        "Version": "2012-10-17",
        "Statement": [
            {
                "Sid": "AllowOnlyTheNamedRuntimeStack",
                "Effect": "Allow",
                "Principal": {"Service": "cloudformation.amazonaws.com"},
                "Action": "sts:AssumeRole",
                "Condition": {
                    "StringEquals": {"aws:SourceAccount": ACCOUNT},
                    "ArnLike": {"aws:SourceArn": stack_source},
                },
            }
        ],
    }
    policy = {
        "Version": "2012-10-17",
        "Statement": [
            stmt("CreateOnlyTaggedRuntimeRole", "iam:CreateRole", runtime_role, role_tag_condition),
            stmt(
                "ReadAndDeleteOnlyRuntimeRole",
                ["iam:GetRole", "iam:ListAttachedRolePolicies", "iam:ListRolePolicies", "iam:GetRolePolicy", "iam:DeleteRole"],
                runtime_role,
            ),
            stmt(
                "TagRuntimeRoleWithoutChangingIdentityTags",
                "iam:TagRole",
                runtime_role,
                {
                    "StringEqualsIfExists": {f"aws:RequestTag/{key}": value for key, value in TAGS.items()},
                    "ForAllValues:StringEquals": {"aws:TagKeys": list(TAGS)},
                    "Null": {"aws:TagKeys": "false"},
                },
            ),
            stmt("ReadOnlyExistingRuntimePolicy", "iam:GetPolicy", runtime_policy),
            stmt(
                "AttachOnlyExistingRuntimePolicy",
                ["iam:AttachRolePolicy", "iam:DetachRolePolicy"],
                runtime_role,
                {"ArnEquals": {"iam:PolicyARN": runtime_policy}},
            ),
            stmt(
                "PassOnlyRuntimeRoleToRolesAnywhere",
                "iam:PassRole",
                runtime_role,
                {"StringEquals": {"iam:PassedToService": "rolesanywhere.amazonaws.com"}},
            ),
            stmt(
                "InitializeOnlyRolesAnywhereServiceLinkedRole",
                "iam:CreateServiceLinkedRole",
                iam_arn("role/aws-service-role/rolesanywhere.amazonaws.com/AWSServiceRoleForRolesAnywhere"),
                {"StringEquals": {"iam:AWSServiceName": "rolesanywhere.amazonaws.com"}},
            ),
            stmt(
                "CreateTaggedRolesAnywhereResourcesInRegion",
                ["rolesanywhere:CreateTrustAnchor", "rolesanywhere:CreateProfile"],
                "*",
                {
                    "StringEquals": {
                        "aws:RequestedRegion": REGION,
                        **{f"aws:RequestTag/{key}": value for key, value in TAGS.items()},
                    },
                    "ForAllValues:StringEquals": {"aws:TagKeys": list(TAGS)},
                    "Null": {"aws:TagKeys": "false"},
                },
            ),
            stmt(
                "TagRolesAnywhereResourcesAtCreation",
                "rolesanywhere:TagResource",
                [ra_arns("trust-anchor"), ra_arns("profile")],
                role_tag_condition,
            ),
            stmt(
                "TagOnlyOwnedRolesAnywhereResources",
                "rolesanywhere:TagResource",
                [ra_arns("trust-anchor"), ra_arns("profile")],
                existing_tag_condition,
            ),
            stmt(
                "UntagOnlyNonIdentityRolesAnywhereTags",
                "rolesanywhere:UntagResource",
                [ra_arns("trust-anchor"), ra_arns("profile")],
                nonidentity_untag,
            ),
            stmt(
                "ManageTaggedTrustAnchorForStack",
                [
                    "rolesanywhere:GetTrustAnchor",
                    "rolesanywhere:UpdateTrustAnchor",
                    "rolesanywhere:EnableTrustAnchor",
                    "rolesanywhere:DisableTrustAnchor",
                    "rolesanywhere:DeleteTrustAnchor",
                ],
                ra_arns("trust-anchor"),
                tagged_resource_condition(),
            ),
            stmt(
                "ManageTaggedProfileForStack",
                [
                    "rolesanywhere:GetProfile",
                    "rolesanywhere:UpdateProfile",
                    "rolesanywhere:EnableProfile",
                    "rolesanywhere:DisableProfile",
                    "rolesanywhere:PutAttributeMapping",
                    "rolesanywhere:DeleteAttributeMapping",
                    "rolesanywhere:DeleteProfile",
                ],
                ra_arns("profile"),
                tagged_resource_condition(),
            ),
            stmt(
                "ReadRolesAnywhereTagsInRegion",
                "rolesanywhere:ListTagsForResource",
                "*",
                {"StringEquals": {"aws:RequestedRegion": REGION, "aws:ResourceAccount": ACCOUNT}},
            ),
        ],
    }
    properties = {
        "RoleName": EXEC_ROLE_NAME,
        "AssumeRolePolicyDocument": trust_policy,
        "Policies": [{"PolicyName": "F4CRuntimeIdentityProvisioning", "PolicyDocument": policy}],
        "Tags": [{"Key": key, "Value": value} for key, value in TAGS.items()],
    }
    return {"Type": "AWS::IAM::Role", "Properties": properties}


def normalize(value: Any, params: dict[str, Any] | None = None) -> Any:
    params = params or {}
    if isinstance(value, Intrinsic):
        if value.tag == "!Ref" and value.value in params:
            return params[value.value]
        if value.tag == "!Sub" and isinstance(value.value, str):
            result = value.value.replace("${AWS::Partition}", "aws")
            for key, param_value in params.items():
                result = result.replace("${" + key + "}", str(param_value))
            return result
        long_tag = {"!Ref": "Ref", "!Sub": "Fn::Sub", "!GetAtt": "Fn::GetAtt", "!If": "Fn::If", "!Equals": "Fn::Equals", "!Join": "Fn::Join"}.get(value.tag, value.tag)
        return {long_tag: normalize(value.value, params)}
    if isinstance(value, dict):
        return {key: normalize(item, params) for key, item in value.items()}
    if isinstance(value, list):
        return [normalize(item, params) for item in value]
    return value


def canonical(value: Any) -> str:
    return json.dumps(value, sort_keys=True, separators=(",", ":"), ensure_ascii=False)


def resolve_parameters(template: dict) -> dict[str, Any]:
    params = template.get("Parameters", {})
    result: dict[str, Any] = {}
    for key, properties in params.items():
        if "Default" in properties:
            result[key] = properties["Default"]
    result.update({"TargetAccountId": ACCOUNT, "WorkloadRegion": REGION})
    return result


def resolve_policy(policy: dict, params: dict) -> dict:
    return normalize(policy, params)


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--baseline", type=Path, default=Path("/tmp/identity-center-baseline.yaml"))
    parser.add_argument("--candidate", type=Path, default=Path("infrastructure/aws/build-intelligence-f4c2-permission-set.candidate.json"))
    parser.add_argument("--output", type=Path, default=Path("improved-train-permission-sets-v5.yaml"))
    parser.add_argument("--diff", type=Path, default=Path("improved-train-permission-sets-v4-v5.diff"))
    parser.add_argument("--provisioner-policy-json", type=Path)
    parser.add_argument("--execution-policy-json", type=Path)
    args = parser.parse_args()

    try:
        baseline_text = args.baseline.read_text(encoding="utf-8")
        baseline = yaml.load(baseline_text, Loader=CloudFormationLoader)
        package = json.loads(args.candidate.read_text(encoding="utf-8"))
    except (OSError, yaml.YAMLError, json.JSONDecodeError) as exc:
        fail(f"cannot load baseline/package: {exc}")
    if not isinstance(baseline, dict):
        fail("baseline root must be a CloudFormation mapping")
    resources = baseline.get("Resources")
    if not isinstance(resources, dict) or set(resources) != ORIGINAL_RESOURCES:
        fail(f"baseline logical resources differ from expected set: {sorted(resources or {})}")
    if resources["ProvisionerPermissionSet"].get("Type") != "AWS::SSO::PermissionSet":
        fail("ProvisionerPermissionSet is not AWS::SSO::PermissionSet")
    if resources["DataTesterPermissionSet"].get("Type") != "AWS::SSO::PermissionSet":
        fail("DataTesterPermissionSet is not AWS::SSO::PermissionSet")
    if resources["ProvisionerAssignment"].get("Type") != "AWS::SSO::Assignment":
        fail("ProvisionerAssignment is not AWS::SSO::Assignment")
    if resources["DataTesterAssignment"].get("Type") != "AWS::SSO::Assignment":
        fail("DataTesterAssignment is not AWS::SSO::Assignment")
    if package.get("AccountId") != ACCOUNT or package.get("Region") != REGION:
        fail("IAM package account/region do not match the target")

    params = resolve_parameters(baseline)
    permission_set = resources["ProvisionerPermissionSet"].setdefault("Properties", {})
    policy = permission_set.get("InlinePolicy")
    if not isinstance(policy, dict) or not isinstance(policy.get("Statement"), list):
        fail("Provisioner inline policy must be a YAML object with a Statement list")
    original_statements = policy["Statement"]
    if len(original_statements) != 8:
        fail(f"expected eight baseline Provisioner statements, found {len(original_statements)}")
    candidate_statements = package["OperatorPermissionSet"]["InlinePolicyCandidate"]["Statement"][:8]
    resolved_original = [normalize(statement, params) for statement in original_statements]
    if canonical(resolved_original) != canonical(candidate_statements):
        fail("the eight supplied baseline statements do not match the established IAM package")

    original_template = copy.deepcopy(baseline)
    delta = build_provisioner_delta()
    existing_sids = {item.get("Sid") for item in original_statements}
    if len(existing_sids) != len(original_statements) or None in existing_sids:
        fail("baseline statement Sids are not unique and explicit")
    if any(item["Sid"] in existing_sids for item in delta):
        fail("baseline already contains one or more reserved F4C5 Sids")
    policy["Statement"].extend(delta)

    execution_role_arn = iam_arn(f"role/{EXEC_ROLE_NAME}")
    execution_role = build_execution_role(execution_role_arn)
    resources["F4CRuntimeIdentityExecutionRole"] = execution_role

    # Structural preservation assertions: only Provisioner InlinePolicy and one
    # new execution role may differ from the exact supplied baseline.
    if set(resources) != ORIGINAL_RESOURCES | {"F4CRuntimeIdentityExecutionRole"}:
        fail("unexpected logical resource changes")
    for protected_id in ("DataTesterPermissionSet", "ProvisionerAssignment", "DataTesterAssignment"):
        if normalize(resources[protected_id], params) != normalize(original_template["Resources"][protected_id], params):
            fail(f"protected resource changed: {protected_id}")
    preserved_provisioner = copy.deepcopy(resources["ProvisionerPermissionSet"])
    original_provisioner = copy.deepcopy(original_template["Resources"]["ProvisionerPermissionSet"])
    preserved_provisioner.setdefault("Properties", {}).pop("InlinePolicy", None)
    original_provisioner.setdefault("Properties", {}).pop("InlinePolicy", None)
    if normalize(preserved_provisioner, params) != normalize(original_provisioner, params):
        fail("ProvisionerPermissionSet changed outside its InlinePolicy")
    for protected_key in ("Parameters", "Outputs"):
        if normalize(baseline.get(protected_key), params) != normalize(original_template.get(protected_key), params):
            fail(f"protected template section changed: {protected_key}")
    if len(policy["Statement"]) != 8 + len(delta):
        fail("unexpected Provisioner statement count after merge")

    resolved_policy = resolve_policy(policy, params)
    policy_json = json.dumps(resolved_policy, sort_keys=True, separators=(",", ":"), ensure_ascii=False)
    nonwhitespace_bytes = len(re.sub(r"\s+", "", policy_json).encode("utf-8"))
    policy_bytes = len(policy_json.encode("utf-8"))
    if nonwhitespace_bytes > 10240 or policy_bytes > 32768:
        fail(f"Provisioner policy exceeds Identity Center quota: {nonwhitespace_bytes} non-whitespace / {policy_bytes} total bytes")

    execution_policy = execution_role["Properties"]["Policies"][0]["PolicyDocument"]
    execution_policy_json = canonical(execution_policy)
    execution_policy_nonwhite = len(re.sub(r"\s+", "", execution_policy_json).encode("utf-8"))
    if execution_policy_nonwhite > 10240:
        fail(f"execution role inline policy exceeds IAM role quota: {execution_policy_nonwhite} non-whitespace bytes")
    if args.provisioner_policy_json:
        args.provisioner_policy_json.write_text(policy_json + "\n", encoding="utf-8")
    if args.execution_policy_json:
        args.execution_policy_json.write_text(execution_policy_json + "\n", encoding="utf-8")

    # Preserve the supplied baseline byte-for-byte outside the two intended
    # edits: append statements before Provisioner's Tags and append one resource
    # before Outputs. This keeps the review diff focused and retains comments,
    # quoting, intrinsic spelling, and the original assignments.
    provisioner_start = baseline_text.find("  ProvisionerPermissionSet:")
    next_resource = baseline_text.find("\n  DataTesterPermissionSet:", provisioner_start)
    tags_position = baseline_text.find("\n      Tags:", provisioner_start, next_resource)
    outputs_position = baseline_text.find("\nOutputs:")
    if min(provisioner_start, next_resource, tags_position, outputs_position) < 0:
        fail("baseline formatting does not expose safe insertion points")

    delta_yaml = yaml.dump(
        delta,
        Dumper=CloudFormationDumper,
        sort_keys=False,
        allow_unicode=True,
        default_flow_style=False,
        width=110,
    )
    indented_delta = "\n".join("          " + line if line else line for line in delta_yaml.rstrip().splitlines())
    output_text = baseline_text[:tags_position] + "\n" + indented_delta + baseline_text[tags_position:]

    resource_yaml = yaml.dump(
        {"F4CRuntimeIdentityExecutionRole": execution_role},
        Dumper=CloudFormationDumper,
        sort_keys=False,
        allow_unicode=True,
        default_flow_style=False,
        width=110,
    )
    indented_resource = "\n".join("  " + line if line else line for line in resource_yaml.rstrip().splitlines())
    outputs_position = output_text.find("\nOutputs:")
    if outputs_position < 0:
        fail("cannot find Outputs insertion point after Provisioner merge")
    output_text = output_text[:outputs_position] + "\n" + indented_resource + output_text[outputs_position:]
    rendered = yaml.load(output_text, Loader=CloudFormationLoader)
    if normalize(rendered, params) != normalize(baseline, params):
        fail("rendered output differs from the validated semantic template")
    args.output.write_text(output_text, encoding="utf-8")
    diff = difflib.unified_diff(
        baseline_text.splitlines(keepends=True),
        output_text.splitlines(keepends=True),
        fromfile="identity-center-baseline.yaml (v4)",
        tofile=args.output.name,
        n=0,
    )
    args.diff.write_text("".join(diff), encoding="utf-8")

    print(f"Template: {args.output}")
    print(f"Diff: {args.diff}")
    print(f"Provisioner statements: 8 preserved + {len(delta)} F4C additions = {len(policy['Statement'])}")
    print(f"Provisioner policy size: {nonwhitespace_bytes}/10240 non-whitespace bytes; {policy_bytes}/32768 total bytes")
    print(f"Execution role inline policy size: {execution_policy_nonwhite}/10240 non-whitespace bytes")
    print("Preserved: Parameters, Outputs, DataTesterPermissionSet, both Assignments, original logical IDs.")
    print("ChangeSet resource delta: Modify ProvisionerPermissionSet; Add F4CRuntimeIdentityExecutionRole.")
    print("CRL import is a direct Roles Anywhere API operation; IAM cannot bind ImportCrl to a TrustAnchorArn.")


if __name__ == "__main__":
    main()
