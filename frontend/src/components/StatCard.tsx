import { Card } from "./Card";

type Tone = "neutral" | "success" | "danger" | "warning";

function toneDotClass(tone: Tone): string {
  switch (tone) {
    case "success":
      return "bg-emerald-500";
    case "danger":
      return "bg-rose-500";
    case "warning":
      return "bg-amber-500";
    case "neutral":
    default:
      return "bg-zinc-400 dark:bg-zinc-500";
  }
}

type StatCardProps = {
  title: string;
  value: React.ReactNode;
  subtitle?: string;
  tone?: Tone;
};

export function StatCard({ title, value, subtitle, tone = "neutral" }: StatCardProps) {
  return (
    <Card
      title={title}
      right={<span className={["inline-block h-2 w-2 rounded-full", toneDotClass(tone)].join(" ")} />}
      className="h-full"
    >
      <div className="tabular-nums text-2xl font-semibold tracking-tight text-zinc-900 dark:text-zinc-50">
        {value}
      </div>
      {subtitle ? (
        <div className="mt-1 text-xs text-zinc-500 dark:text-zinc-400">{subtitle}</div>
      ) : null}
    </Card>
  );
}
