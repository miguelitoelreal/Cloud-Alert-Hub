import type { PropsWithChildren } from "react";

type CardProps = PropsWithChildren<{
  title?: string;
  right?: React.ReactNode;
  className?: string;
  titleClassName?: string;
  headerClassName?: string;
  bodyClassName?: string;
}>;

export function Card({
  title,
  right,
  className,
  titleClassName,
  headerClassName,
  bodyClassName,
  children,
}: CardProps) {
  return (
    <section
      className={[
        "rounded-lg border border-zinc-200 bg-white dark:border-zinc-800 dark:bg-zinc-900",
        className ?? "",
      ].join(" ")}
    >
      {title ? (
        <header
          className={[
            "flex flex-wrap items-center justify-between gap-4 border-b border-zinc-200 px-4 py-3 dark:border-zinc-800",
            headerClassName ?? "",
          ].join(" ")}
        >
          <div
            className={[
              "text-sm font-medium tracking-tight text-zinc-900 dark:text-zinc-100",
              titleClassName ?? "",
            ].join(" ")}
          >
            {title}
          </div>
          {right ? <div>{right}</div> : null}
        </header>
      ) : null}
      <div className={["p-4", bodyClassName ?? ""].join(" ")}>{children}</div>
    </section>
  );
}
