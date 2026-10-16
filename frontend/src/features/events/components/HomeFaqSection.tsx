import { ChevronDown } from "lucide-react";

const BOX_OFFICE_FAQS = [
  {
    q: "How long are selected seats held?",
    a: "Once you proceed to checkout, your seats are held for 5 minutes while you complete payment.",
  },
  {
    q: "How many tickets can I purchase per order?",
    a: "Each order is limited to 4 seats to keep high-demand releases fair for all fans.",
  },
  {
    q: "How will I receive my tickets?",
    a: "Digital QR tickets are issued immediately after confirmation and can be scanned straight from your phone at the gate.",
  },
  {
    q: "What happens if an event is postponed or cancelled?",
    a: "Your tickets remain valid for rescheduled dates. If an event is cancelled, a full refund is issued automatically to your original payment method.",
  },
];

export function HomeFaqSection() {
  return (
    <section id="faq" className="border-t border-border bg-background py-14 sm:py-16">
      <div className="mx-auto max-w-7xl px-4 sm:px-6 lg:px-8">
        <div className="grid grid-cols-1 gap-10 lg:grid-cols-12 lg:gap-14">
          <div className="space-y-3 lg:col-span-5">
            <p className="text-xs font-bold uppercase tracking-widest text-primary">
              FAQ
            </p>
            <h2 className="text-2xl font-black tracking-tight text-foreground sm:text-3xl">
              Common questions
            </h2>
            <p className="text-xs leading-relaxed text-muted-foreground sm:text-sm">
              Quick answers on seat holds, order limits, and mobile tickets.
            </p>
            <div className="pt-1">
              <a
                href="mailto:support@chaoticstarsea.com"
                className="inline-flex items-center text-xs font-bold text-primary transition-colors hover:text-primary/80"
              >
                Need help? Contact Box Office Support →
              </a>
            </div>
          </div>

          <div className="space-y-3 lg:col-span-7">
            {BOX_OFFICE_FAQS.map((faq) => (
              <details
                key={faq.q}
                className="group rounded-lg border border-border bg-card p-4 transition-all duration-200 hover:border-primary/40 open:border-primary/40 open:shadow-xs"
              >
                <summary className="flex cursor-pointer list-none items-center justify-between text-sm font-bold text-foreground">
                  <span>{faq.q}</span>
                  <ChevronDown className="h-4 w-4 shrink-0 text-muted-foreground transition-transform duration-200 group-open:rotate-180" />
                </summary>
                <p className="mt-3 border-t border-border/50 pt-3 text-xs leading-relaxed text-muted-foreground">
                  {faq.a}
                </p>
              </details>
            ))}
          </div>
        </div>
      </div>
    </section>
  );
}
