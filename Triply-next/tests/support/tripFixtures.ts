export const SAMPLE_TRIP_ID = "22222222-2222-4222-8222-222222222222";
export const SAMPLE_SHARE_TOKEN = "mock-share-token";
export const SAMPLE_SHARE_URL = `http://127.0.0.1:3000/share/${SAMPLE_SHARE_TOKEN}`;

export const sampleOwnerTrip = {
  tripId: SAMPLE_TRIP_ID,
  createdAt: "2030-03-01T10:00:00.000Z",
  shareUrl: SAMPLE_SHARE_URL,
  destination: "Wellington",
  departDate: "2030-03-20",
  returnDate: "2030-03-24",
  advice:
    "Start near the cable car, keep the waterfront clustered together, and leave room for a slower evening stroll.",
  itinerary: [
    {
      day: 1,
      date: "2030-03-20",
      summary: "Ride the cable car, explore central Wellington, and eat by the water.",
      schedule: [
        {
          time: "09:00",
          title: "Cable Car Lookout",
          category: "landmark",
          transportMode: "walk",
          transfer: "A short uphill walk from the station.",
          durationMinutes: 90,
          place: {
            name: "Cable Car Lookout",
            canonicalName: "Wellington Cable Car",
            placeType: "viewpoint",
            area: "Central City",
            address: null,
            lat: -41.2865,
            lng: 174.7689,
            mapQuery: "Wellington Cable Car",
          },
          parking: null,
          notes: "Go early for a calmer lookout and softer morning light.",
        },
        {
          time: "12:30",
          title: "Waterfront Lunch",
          category: "food",
          transportMode: "walk",
          transfer: "Head downhill toward the harbour promenade.",
          durationMinutes: 75,
          place: {
            name: "Waterfront Lunch",
            canonicalName: null,
            placeType: "restaurant",
            area: "Waterfront",
            address: null,
            lat: null,
            lng: null,
            mapQuery: "Wellington waterfront lunch",
          },
          parking: null,
          notes: "Pick a relaxed spot with an outdoor table if the weather is clear.",
        },
      ],
    },
    {
      day: 2,
      date: "2030-03-21",
      summary: "Keep the second day lighter with a museum stop and scenic walk.",
      schedule: [
        {
          time: "10:00",
          title: "Museum Morning",
          category: "other",
          transportMode: "walk",
          transfer: "Stay within the central city grid to keep travel light.",
          durationMinutes: 120,
          place: {
            name: "Museum Morning",
            canonicalName: "Museum of New Zealand Te Papa Tongarewa",
            placeType: "museum",
            area: "Te Aro",
            address: null,
            lat: null,
            lng: null,
            mapQuery: "Te Papa Wellington",
          },
          parking: null,
          notes: "Focus on one or two exhibits so the day keeps breathing room.",
        },
      ],
    },
  ],
};

export const sampleTripList = [
  {
    id: sampleOwnerTrip.tripId,
    destination: sampleOwnerTrip.destination,
    departDate: sampleOwnerTrip.departDate,
    returnDate: sampleOwnerTrip.returnDate,
    createdAt: sampleOwnerTrip.createdAt,
    shareUrl: sampleOwnerTrip.shareUrl,
  },
];

export const sampleSharedTrip = buildSharedTripFromOwnerTrip();

export const sampleTripCreatedResponse = buildTripCreatedResponse();

export const samplePoiImagesResponse = {
  cacheKey: "wellington|wellington cable car|viewpoint",
  destination: "Wellington",
  name: "Cable Car Lookout",
  canonicalName: "Wellington Cable Car",
  placeType: "viewpoint",
  category: "landmark",
  images: [
    {
      url: "https://images.example.test/cable-car-1.jpg",
      source: "wikimedia",
      pageUrl: "https://commons.wikimedia.org/wiki/File:CableCarOne.jpg",
      license: "CC BY-SA 4.0",
      author: "Triply Tests",
      attributionText: "Photo by Triply Tests via Wikimedia Commons",
    },
    {
      url: "https://images.example.test/cable-car-2.jpg",
      source: "stock",
      pageUrl: "https://images.example.test/cable-car-2",
      license: "Royalty Free",
      author: "Triply Tests",
      attributionText: "Photo by Triply Tests via stock library",
    },
  ],
  cachedAt: "2030-03-01T10:00:00.000Z",
  expiresAt: "2030-03-02T10:00:00.000Z",
};

export function buildTripListFromOwnerTrip(ownerTrip = sampleOwnerTrip) {
  return [
    {
      id: ownerTrip.tripId,
      destination: ownerTrip.destination,
      departDate: ownerTrip.departDate,
      returnDate: ownerTrip.returnDate,
      createdAt: ownerTrip.createdAt,
      shareUrl: ownerTrip.shareUrl,
    },
  ];
}

export function buildTripCreatedResponse(ownerTrip = sampleOwnerTrip) {
  const createdTrip = { ...ownerTrip };
  delete (createdTrip as Partial<typeof createdTrip>).createdAt;
  return {
    ...createdTrip,
    shareUrl: createdTrip.shareUrl ?? SAMPLE_SHARE_URL,
  };
}

export function buildSharedTripFromOwnerTrip(ownerTrip = sampleOwnerTrip) {
  const sharedTrip = { ...ownerTrip };
  delete (sharedTrip as Partial<typeof sharedTrip>).tripId;
  delete (sharedTrip as Partial<typeof sharedTrip>).createdAt;
  delete (sharedTrip as Partial<typeof sharedTrip>).shareUrl;
  return sharedTrip;
}
