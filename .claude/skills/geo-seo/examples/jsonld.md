# JSON-LD

Rule: JSON-LD only repeats what the visible page shows. Full templates: `assets/jsonld/provider-page.json`, `assets/jsonld/listing-page.json`.

## Good (provider with a published price)

```json
{
  "@context": "https://schema.org",
  "@graph": [
    { "@type": "BreadcrumbList", "itemListElement": [
      { "@type": "ListItem", "position": 1, "name": "EOR providers", "item": "https://eorprovider.com/" },
      { "@type": "ListItem", "position": 2, "name": "Deel", "item": "https://eorprovider.com/providers/deel" } ] },
    { "@type": "Organization", "@id": "https://eorprovider.com/providers/deel#org", "name": "Deel",
      "url": "https://www.deel.com/", "foundingDate": "2019",
      "address": { "@type": "PostalAddress", "addressCountry": "US" } },
    { "@type": "Service", "name": "Deel Employer of Record", "serviceType": "Employer of Record",
      "provider": { "@id": "https://eorprovider.com/providers/deel#org" },
      "offers": { "@type": "Offer", "price": 599, "priceCurrency": "USD",
        "priceSpecification": { "@type": "UnitPriceSpecification", "price": 599, "priceCurrency": "USD",
          "unitText": "per employee per month", "referenceQuantity": { "@type": "QuantitativeValue", "value": 1, "unitCode": "MON" } },
        "url": "https://www.deel.com/pricing" } }
  ]
}
```

## Bad

```json
{ "@type": "Product", "name": "Deel",
  "aggregateRating": { "@type": "AggregateRating", "ratingValue": 4.9, "reviewCount": 1200 },
  "offers": { "@type": "Offer", "price": "Contact us" } }
```

Why bad: the rating is not shown on the page (or is our own opinion of a third party), `price` is not a number, and a quote-only provider should have no `Offer` at all.

## In C#

Build the graph from records or `Dictionary<string, object?>`, drop null values, serialize with `System.Text.Json`:

```csharp
var json = JsonSerializer.Serialize(graph, new JsonSerializerOptions { DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull });
// Default encoder escapes < and > as < / >, so a name containing "</script>" cannot close the tag.
```

Then render with `@Html.Raw(json)` inside `<script type="application/ld+json">`. Never build JSON by string concatenation.
