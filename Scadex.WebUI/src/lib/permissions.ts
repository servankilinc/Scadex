import type { PermissionDto } from '@/models/permission';

/** İzin kataloğunun ekran yardımcıları — Roller → İzinler dialogunun gruplaması ve etiketleri. */

/** Seed'deki `Permission.Category` değerleri (İngilizce anahtar) → ekranda görünen ad. Bilinmeyen kategori olduğu gibi görünür. */
const CATEGORY_LABELS: Record<string, string> = {
  Diagram: 'Diyagram',
  Admin: 'Yönetim',
  Access: 'Geçiş',
  RemoteDesk: 'Uzak Masaüstü',
  Signalization: 'Sinyalizasyon'
};

export function permissionCategoryLabel(category: string): string {
  return CATEGORY_LABELS[category] ?? category;
}

/** Katalogdaki sırayı koruyarak kategoriye göre gruplar (`Object.groupBy` hedef lib'e bağlı, kullanılmadı). */
export function groupByCategory(permissions: PermissionDto[]): [string, PermissionDto[]][] {
  const groups = new Map<string, PermissionDto[]>();
  for (const permission of permissions) {
    const group = groups.get(permission.category);
    if (group) group.push(permission);
    else groups.set(permission.category, [permission]);
  }
  return [...groups.entries()];
}
