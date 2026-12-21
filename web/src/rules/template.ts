/** A value for a message placeholder: a part name, a list, or a number. */
export type TemplateArg = string | number;

const placeholder = /\{(\d+)(?::F(\d))?\}/g;

/**
 * Fills "{0}" and "{1:F2}" placeholders, the same way as the Unity rules engine.
 * Numbers print as they are, or with a fixed number of decimals; `decimal` swaps the decimal point
 * (a comma for Turkish). A placeholder without a value stays as it is.
 */
export function fill(template: string, args: readonly TemplateArg[], decimal = '.'): string {
  return template.replace(placeholder, (match, index: string, digits: string | undefined) => {
    const value = args[Number(index)];
    if (value === undefined) return match;
    if (typeof value === 'string') return value;
    const text = digits === undefined ? String(value) : value.toFixed(Number(digits));
    return decimal === '.' ? text : text.replace('.', decimal);
  });
}

/** The placeholders of a template, sorted, e.g. ["{0}", "{1:F2}"]: a translation must keep the same set. */
export function placeholders(template: string): string[] {
  return (template.match(placeholder) ?? []).sort();
}
