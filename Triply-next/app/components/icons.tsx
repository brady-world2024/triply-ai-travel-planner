// app/components/icons.tsx
import {
  Utensils,
  Landmark,
  Bus,
  Train,
  Car,

  Footprints,
  Hotel,
  Trees,
  ShoppingBag,
  Activity,
  Coffee,
  Bed,
  MapPin,
  Cable,
  Ship,
  Plane,
  HelpCircle,
} from "lucide-react";

export function iconByCategory(category: string) {
  switch (category) {
    case "food":
      return Utensils;
    case "landmark":
      return Landmark;
    case "hotel":
      return Hotel;
    case "nature":
      return Trees;
    case "shopping":
      return ShoppingBag;
    case "activity":
      return Activity;
    case "rest":
      return Bed;
    case "transport":
      return MapPin;
    default:
      return HelpCircle;
  }
}

export function iconByTransportMode(mode: string) {
  switch (mode) {
    case "walk":
      return Footprints;
    case "bus":
      return Bus;
    case "train":
      return Train;
    case "car":
      return Car;
    case "taxi":
      return Car;
    case "ferry":
      return Ship;
    case "cableCar":
      return Cable;
    case "flight":
      return Plane;
    case "none":
      return Coffee;
    default:
      return MapPin;
  }
}
