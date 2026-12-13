import { useState } from "react";

type CloudProviderAvatarProps = {
  name: string;
  logoUrl?: string | null;
  sizeClassName?: string;
};

const KNOWN_LOGOS: Record<string, string> = {
  aws: "https://www.google.com/s2/favicons?domain=aws.amazon.com&sz=64",
  "amazon web services": "https://www.google.com/s2/favicons?domain=aws.amazon.com&sz=64",
  azure: "https://www.google.com/s2/favicons?domain=azure.microsoft.com&sz=64",
  "microsoft 365": "https://www.google.com/s2/favicons?domain=microsoft.com&sz=64",
  "google cloud": "https://cdn.simpleicons.org/googlecloud/4285F4",
  gcp: "https://cdn.simpleicons.org/googlecloud/4285F4",
  cloudflare: "https://cdn.simpleicons.org/cloudflare/F38020",
  github: "https://cdn.simpleicons.org/github/181717",
  gitlab: "https://cdn.simpleicons.org/gitlab/FC6D26",
  openai: "https://cdn.simpleicons.org/openai/412991",
  vercel: "https://cdn.simpleicons.org/vercel/000000",
  twilio: "https://cdn.simpleicons.org/twilio/F22F46",
  digitalocean: "https://cdn.simpleicons.org/digitalocean/0080FF",
  oracle: "https://cdn.simpleicons.org/oracle/F80000",
  "oracle cloud": "https://cdn.simpleicons.org/oracle/F80000",
  netlify: "https://cdn.simpleicons.org/netlify/00C7B7",
  render: "https://cdn.simpleicons.org/render/46E3B7",
  stripe: "https://cdn.simpleicons.org/stripe/635BFF",
  supabase: "https://cdn.simpleicons.org/supabase/3ECF8E",
  datadog: "https://cdn.simpleicons.org/datadog/632CA6",
  discord: "https://cdn.simpleicons.org/discord/5865F2",
  atlassian: "https://cdn.simpleicons.org/atlassian/0052CC",
  railway: "https://www.google.com/s2/favicons?domain=railway.app&sz=64",
  heroku: "https://cdn.simpleicons.org/heroku/430098",
  slack: "https://cdn.simpleicons.org/slack/4A154B",
};

function resolveLogoUrl(name: string, logoUrl?: string | null): string {
  const trimmed = logoUrl?.trim();
  if (trimmed) return trimmed;
  const key = name.trim().toLowerCase();
  return KNOWN_LOGOS[key] ?? "";
}

function providerInitials(name: string): string {
  return name
    .split(" ")
    .filter(Boolean)
    .map((part) => part[0])
    .join("")
    .slice(0, 2)
    .toUpperCase();
}

export function CloudProviderAvatar({
  name,
  logoUrl,
  sizeClassName = "h-10 w-10",
}: CloudProviderAvatarProps) {
  const resolved = resolveLogoUrl(name, logoUrl);
  const [failed, setFailed] = useState(false);

  return (
    <div
      className={[
        "relative flex shrink-0 items-center justify-center overflow-hidden rounded-lg border border-zinc-200 bg-white dark:border-zinc-700 dark:bg-zinc-100",
        sizeClassName,
      ].join(" ")}
    >
      {resolved && !failed ? (
        <img
          src={resolved}
          alt={name}
          loading="lazy"
          className="h-full w-full object-contain p-1.5"
          onError={() => setFailed(true)}
        />
      ) : (
        <span className="text-xs font-semibold text-zinc-700">
          {providerInitials(name)}
        </span>
      )}
    </div>
  );
}
