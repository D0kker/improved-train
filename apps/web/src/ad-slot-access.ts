export function isAdSlotEnabled(
  nodeEnvironment: string | undefined,
  flag: string | undefined,
) {
  return nodeEnvironment !== "production" && flag === "true";
}
