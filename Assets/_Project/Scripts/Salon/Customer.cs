using CutiePie.Core;
using CutiePie.Core.Data;
using UnityEngine;
using UnityEngine.EventSystems;

namespace CutiePie.Salon
{
    /// <summary>Müşterinin yaşam döngüsündeki durumu.</summary>
    public enum CustomerState
    {
        WalkingIn = 0,
        Seated = 1,
        LeavingAngry = 2,

        /// <summary>Doğru teslimden sonra mutlu ayrılış.</summary>
        LeavingHappy = 3,

        /// <summary>Doğru sipariş teslim edildi, masada yiyor (sabır akmaz).</summary>
        Eating = 4,

        /// <summary>Boş masa yokken kapının önünde bekliyor (G41); sabır masadakinden yavaş akar, sipariş henüz yok.</summary>
        WaitingAtDoor = 5,

        /// <summary>Masada, istediği pasta kalmadı: üzgün bekliyor (sabır akmaz, servis edilemez), sonra gidecek.</summary>
        WaitingWithoutCake = 6,

        /// <summary>Cezasız üzgün ayrılış: pastası kalmadı ya da pastalar bitip kapı kapandı.</summary>
        LeavingWithoutCake = 7
    }

    /// <summary>
    /// Salon müşterisi: girişten masasına yürür, oturunca siparişini gösterir ve sabrı azalır.
    /// Sabır biterse kızgın olarak girişe yürüyüp yok olur.
    /// Otururken dokunulursa SalonEvents.CustomerTapped yayınlar (sipariş fişe düşer); dokunma alanı prefab'taki BoxCollider2D'dir.
    /// Teslim kararını OrderDelivery verir; müşteri yalnızca sonucu oynar (StartEating / RejectOrder).
    /// Round bitince (GameEvents.RoundEnded) olduğu yerde donar: yürümez, sabrı akmaz, dokunma yok sayılır.
    /// Görünüm: SalonSettings.customerLooks'tan rastgele bir karakter; sabra göre normal → sabırsız → kızgın, yerken mutlu.
    /// Karakter yoksa CustomerTypeData.sprite ya da tipin yer tutucu rengi.
    /// Sıralama (SalonSortOrder.Depth): yürürken her karede ayak y'sine göre (aşağıdaki önde; masanın önünden geçerken önde,
    /// arkasından geçerken arkada), otururken ve yerken kendi masasının sandalyesiyle masası arasında çizilir.
    /// Yürürken iki kareli tam boy çizim oynar (walkFramesPerSecond), oturunca büst görseline dönülür.
    /// Sabrı bitip giderken üzgün yürüme kareleri (CustomerLook.sadWalk1/2) oynar; yoksa normal yürüme kareleri.
    /// Kapıda bekleme (G41): CustomerSpawner boş masa yokken müşteriyi InitWaiting ile kapıda başlatır. Müşteri bekleme
    /// yerine yürür, ayakta durur (walk1; sabır kırmızıysa sadWalk1) ve sabrı doorPatienceDrainMultiplier hızında azalır.
    /// Masa boşalınca AssignTable ile masaya yürür; sabrı refillPatienceOnSeat açıksa tam dolar. Sabrı kapıda biterse
    /// masadakiyle aynı LeaveAngry yolundan gider (CustomerLeftAngry, masa sırası -1).
    /// İstediği pasta kalmazsa CustomerSpawner LoseCake çağırır: sabır barı gizlenir, balon pastanın kalmadığını gösterir,
    /// noCakeWaitSeconds sonra gider (GameEvents.CustomerLeftWithoutCake) ve masa temiz boşalır.
    /// </summary>
    public class Customer : MonoBehaviour, IPointerClickHandler
    {
        [SerializeField] private SpriteRenderer body;
        [SerializeField] private OrderBubble orderBubble;
        [SerializeField] private PatienceBar patienceBar;

        private SalonSettings settings;
        private Vector3 exitPosition;
        private float patienceMax;
        private float patienceLeft;
        private float eatTimeLeft;
        private float shakeTimeLeft;
        private float noCakeTimeLeft;
        private Vector3 bodyBasePosition;
        private float walkTime;
        private CustomerLook look;
        private bool initialized;

        // Kapıda beklerken yürünen bekleme yeri ve oraya varılıp varılmadığı.
        private Vector3 queueTarget;
        private bool atQueueSpot;

        /// <summary>Round bitti; müşteri olduğu yerde durur.</summary>
        public bool IsFrozen { get; private set; }

        public int Id { get; private set; }
        public CustomerTypeData Type { get; private set; }
        public Table Table { get; private set; }
        public CustomerOrder Order { get; private set; }
        public CustomerState State { get; private set; }

        /// <summary>Gövde görseli; fişteki müşteri işareti bunu kopyalar.</summary>
        public SpriteRenderer Body => body;

        /// <summary>Kalan sabır oranı (0-1).</summary>
        public float PatienceRatio => patienceMax > 0f ? patienceLeft / patienceMax : 0f;

        /// <summary>Sabır barı yeşil mi (bahşiş koşulu)?</summary>
        public bool IsPatienceGreen => settings != null && settings.IsPatienceGreen(PatienceRatio);

        /// <summary>Olaylarda taşınan hafif bilgi.</summary>
        public CustomerInfo Info => new CustomerInfo(Id, Type, Table != null ? Table.Index : -1);

        /// <summary>
        /// Pastası olmadığı için gidince ayarlardaki ceza (kombo, can) uygulansın mı? Pastalar bitip kapı kapanınca
        /// CustomerSpawner kapatır; müşteri o zaman yalnızca sayılır.
        /// </summary>
        public bool NoCakePenalty { get; set; } = true;

        /// <summary>Kapıda bekliyor mu? (CustomerSpawner kuyruğu bununla günceller.)</summary>
        public bool IsWaitingAtDoor => State == CustomerState.WaitingAtDoor;

        /// <summary>
        /// CustomerSpawner oluşturduktan hemen sonra çağırır: müşteri ayrılmış masasına yürür.
        /// patienceSeconds: round başında belirlenen tam sabır.
        /// </summary>
        public void Init(int id, CustomerTypeData type, float patienceSeconds, Table table, CustomerOrder order, Vector3 exit, SalonSettings salonSettings) =>
            Begin(id, type, patienceSeconds, table, order, exit, salonSettings, CustomerState.WalkingIn);

        /// <summary>
        /// Boş masa yokken CustomerSpawner çağırır: müşteri masasız ve siparişsiz başlar, bekleme yerine yürür.
        /// Sabır barı hemen görünür. Sipariş, masa atandığında (AssignTable) seçilir.
        /// </summary>
        public void InitWaiting(int id, CustomerTypeData type, float patienceSeconds, Vector3 queuePosition, Vector3 exit,
            SalonSettings salonSettings)
        {
            queueTarget = queuePosition;
            atQueueSpot = false;
            Begin(id, type, patienceSeconds, null, null, exit, salonSettings, CustomerState.WaitingAtDoor);

            if (patienceBar != null)
            {
                SetPatienceBarOffset(settings.doorPatienceBarOffsetY);
                patienceBar.Show();
                patienceBar.SetRatio(PatienceRatio);
            }
        }

        /// <summary>Kuyrukta öne geçince CustomerSpawner yeni bekleme yerini verir; müşteri oraya yürür.</summary>
        public void MoveToQueueSpot(Vector3 position)
        {
            if (State != CustomerState.WaitingAtDoor || queueTarget == position)
            {
                return;
            }

            queueTarget = position;
            atQueueSpot = false;
        }

        /// <summary>
        /// Kapıda bekleyen müşteriye masa verir (masa önceden Reserve edilmiş olmalı); müşteri masaya yürür.
        /// Sabır tam dolar (refillPatienceOnSeat kapalıysa kaldığı yerden devam eder); yürürken akmaz. Kapıda değilse false döner.
        /// </summary>
        public bool AssignTable(Table table, CustomerOrder order)
        {
            if (!initialized || State != CustomerState.WaitingAtDoor || table == null)
            {
                return false;
            }

            Table = table;
            Order = order;
            if (settings.refillPatienceOnSeat)
            {
                patienceLeft = patienceMax;
            }

            State = CustomerState.WalkingIn;
            walkTime = 0f;

            if (patienceBar != null)
            {
                patienceBar.Hide();
                SetPatienceBarOffset(settings.customerPatienceBarOffsetY);
            }

            // Yürüme kareleri yoksa kapıdaki üzgün kare yürürken kalmasın.
            if (HasMoodArt && !look.HasWalk)
            {
                mood = Mood.None;
                SetMood(Mood.Normal);
            }

            UpdateWalk();
            ApplySortOrder();
            return true;
        }

        private void Begin(int id, CustomerTypeData type, float patienceSeconds, Table table, CustomerOrder order, Vector3 exit,
            SalonSettings salonSettings, CustomerState startState)
        {
            Id = id;
            Type = type;
            Table = table;
            Order = order;
            exitPosition = exit;
            settings = salonSettings;
            patienceMax = patienceSeconds;
            patienceLeft = patienceSeconds;
            State = startState;
            name = $"Customer_{id}";

            ApplyAppearance();
            ApplySortOrder();
            if (body != null)
            {
                bodyBasePosition = body.transform.localPosition;
            }

            UpdateWalk();

            if (orderBubble != null)
            {
                // Balonun tüm hâlleri birlikte büyür (G46); görselli ve yer tutucu müşteride aynı.
                if (settings != null)
                {
                    orderBubble.transform.localScale = new Vector3(settings.orderBubbleScale, settings.orderBubbleScale, 1f);
                }

                orderBubble.Hide();
            }

            if (patienceBar != null)
            {
                patienceBar.Initialize(settings);
                patienceBar.Hide();
            }

            initialized = true;
        }

        private void OnEnable() => GameEvents.RoundEnded += HandleRoundEnded;

        private void OnDisable() => GameEvents.RoundEnded -= HandleRoundEnded;

        private void HandleRoundEnded(RoundResult result) => Freeze();

        /// <summary>Müşteriyi olduğu yerde durdurur (yürüme, sabır, yeme ve ayrılış durur).</summary>
        public void Freeze()
        {
            IsFrozen = true;
            StopShake();
        }

        private void Update()
        {
            if (!initialized || IsFrozen)
            {
                return;
            }

            switch (State)
            {
                case CustomerState.WalkingIn:
                    if (Table == null)
                    {
                        Destroy(gameObject);
                        return;
                    }

                    UpdateWalk();
                    if (MoveTowards(Table.SeatPoint.position))
                    {
                        Sit();
                    }
                    else
                    {
                        ApplySortOrder();
                    }

                    break;

                case CustomerState.WaitingAtDoor:
                    UpdateWaitingAtDoor();
                    break;

                case CustomerState.Seated:
                    // Masada sabır tam hızda akar (yürürken akmaz; kapıda yavaş akar).
                    patienceLeft -= Time.deltaTime;
                    if (patienceBar != null)
                    {
                        patienceBar.SetRatio(PatienceRatio);
                    }

                    UpdateMoodFromPatience();
                    UpdateShake();

                    if (patienceLeft <= 0f)
                    {
                        LeaveAngry();
                    }

                    break;

                case CustomerState.Eating:
                    eatTimeLeft -= Time.deltaTime;
                    if (eatTimeLeft <= 0f)
                    {
                        LeaveHappy();
                    }

                    break;

                case CustomerState.WaitingWithoutCake:
                    noCakeTimeLeft -= Time.deltaTime;
                    if (noCakeTimeLeft <= 0f)
                    {
                        LeaveWithoutCake();
                    }

                    break;

                case CustomerState.LeavingAngry:
                case CustomerState.LeavingHappy:
                case CustomerState.LeavingWithoutCake:
                    UpdateWalk();
                    if (MoveTowards(exitPosition))
                    {
                        Destroy(gameObject);
                    }
                    else
                    {
                        ApplySortOrder();
                    }

                    break;
            }
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            // Yalnızca oturan müşterinin siparişi alınır (yürürken veya giderken dokunma yok sayılır).
            if (initialized && !IsFrozen && !SalonInput.IsLocked && State == CustomerState.Seated)
            {
                SalonEvents.RaiseCustomerTapped(this);
            }
        }

        private void Sit()
        {
            State = CustomerState.Seated;
            StopWalk();
            ApplySortOrder();

            if (orderBubble != null)
            {
                orderBubble.Show(Order, settings);
            }

            if (patienceBar != null)
            {
                // refillPatienceOnSeat kapalıysa kapıdan gelenin sabrı kaldığı yerden gösterilir (diğerlerinde 1).
                patienceBar.Show();
                patienceBar.SetRatio(PatienceRatio);
            }

            GameEvents.RaiseCustomerSeated(Info);
        }

        // Kapıda: sabır yavaş akar; bekleme yerine yürür, varınca ayakta durur. Sabır biterse masadakiyle aynı yoldan gider.
        private void UpdateWaitingAtDoor()
        {
            patienceLeft -= Time.deltaTime * settings.doorPatienceDrainMultiplier;
            if (patienceBar != null)
            {
                patienceBar.SetRatio(PatienceRatio);
            }

            if (patienceLeft <= 0f)
            {
                LeaveAngry();
                return;
            }

            if (atQueueSpot)
            {
                ShowDoorIdleFrame();
                return;
            }

            UpdateWalk();
            if (MoveTowards(queueTarget))
            {
                atQueueSpot = true;
                ShowDoorIdleFrame();
            }

            ApplySortOrder();
        }

        // Kapıda sabır kırmızı mı? (Kırmızıda üzgün kare gösterilir.)
        private bool IsDoorPatienceRed => State == CustomerState.WaitingAtDoor && PatienceRatio <= settings.patienceRedThreshold;

        // Ayakta bekleme karesi: sabır kırmızıysa (ve üzgün kareler varsa) sadWalk1, değilse walk1.
        // Yürüme kareleri yoksa büst görseli kalır (oturma büstü yerine ayakta çizim olmadığı için).
        private void ShowDoorIdleFrame()
        {
            if (body == null || !HasMoodArt)
            {
                return;
            }

            walkTime = 0f;
            Sprite frame = IsDoorPatienceRed && look.HasSadWalk ? look.sadWalk1 : look.HasWalk ? look.walk1 : null;
            if (frame != null && body.sprite != frame)
            {
                DrawBody(frame);
            }
        }

        /// <summary>
        /// OrderDelivery doğru teslimde çağırır: sabır durur, balon ve bar gizlenir; eatDurationSeconds sonra mutlu ayrılır.
        /// </summary>
        public void StartEating()
        {
            if (State != CustomerState.Seated)
            {
                return;
            }

            State = CustomerState.Eating;
            eatTimeLeft = settings.eatDurationSeconds;
            StopShake();
            HideOverlays();
            SetMood(Mood.Happy);
        }

        /// <summary>OrderDelivery yanlış teslimde çağırır: müşteri başını sallar, oturmaya ve beklemeye devam eder.</summary>
        public void RejectOrder()
        {
            if (State == CustomerState.Seated)
            {
                shakeTimeLeft = settings.rejectShakeDuration;
            }
        }

        /// <summary>
        /// Oturan müşterinin istediği pasta kalmadı: sabrı durur, balonda nedeni görünür ve noCakeWaitSeconds sonra gider.
        /// Oturmuyorsa hiçbir şey yapmaz.
        /// </summary>
        public void LoseCake()
        {
            if (State != CustomerState.Seated)
            {
                return;
            }

            State = CustomerState.WaitingWithoutCake;
            noCakeTimeLeft = settings.noCakeWaitSeconds;
            StopShake();
            if (patienceBar != null)
            {
                patienceBar.Hide();
            }

            if (orderBubble != null)
            {
                orderBubble.ShowNoCake(Order, settings);
            }

            SetMood(Mood.Sad);
            SalonEvents.RaiseCustomerCakeMissing(this);
        }

        /// <summary>Kapıda bekleyen müşteri cezasız ve olaysız gider (pastalar bitti, kapı kapandı).</summary>
        public void LeaveDoor()
        {
            if (State == CustomerState.WaitingAtDoor)
            {
                StartLeavingWithoutCake();
            }
        }

        // Masa temiz boşalır: müşteriye tepsi verilmemiştir, tezgâhtaki tepsiye dokunulmaz.
        private void LeaveWithoutCake()
        {
            CustomerInfo info = Info;
            StartLeavingWithoutCake();
            if (Table != null)
            {
                Table.Release();
            }

            GameEvents.RaiseCustomerLeftWithoutCake(info, NoCakePenalty && settings.noCakeResetsCombo,
                NoCakePenalty && settings.noCakeCostsLife);
        }

        private void StartLeavingWithoutCake()
        {
            State = CustomerState.LeavingWithoutCake;
            ApplySortOrder();
            HideOverlays();
            walkTime = 0f;
            UpdateWalk();
        }

        private void LeaveHappy()
        {
            State = CustomerState.LeavingHappy;
            ApplySortOrder();

            // Masa kirli kalır (boş tabak); oyuncu dokunarak temizler.
            if (Table != null)
            {
                Table.MarkDirty();
            }
        }

        private void UpdateShake()
        {
            if (shakeTimeLeft <= 0f || body == null)
            {
                return;
            }

            shakeTimeLeft -= Time.deltaTime;
            if (shakeTimeLeft <= 0f)
            {
                StopShake();
                return;
            }

            float offset = Mathf.Sin(shakeTimeLeft * settings.rejectShakeFrequency) * settings.rejectShakeAmplitude;
            body.transform.localPosition = bodyBasePosition + new Vector3(offset, 0f, 0f);
        }

        private void StopShake()
        {
            shakeTimeLeft = 0f;
            if (body != null)
            {
                body.transform.localPosition = bodyBasePosition;
            }
        }

        private void LeaveAngry()
        {
            State = CustomerState.LeavingAngry;
            ApplySortOrder();
            StopShake();
            HideOverlays();

            // Üzgün yürüme kareleri varsa yüz ifadesini onlar taşır; büst ayrıca çizilmez.
            // Yoksa eski davranış: kızgın büst (yürüme kareleri varsa yürürken onlara geçilir).
            if (HasMoodArt && look.HasSadWalk)
            {
                walkTime = 0f;
                UpdateWalk();
            }
            else
            {
                SetMood(Mood.Angry);
            }

            // Olay masa boşaltılmadan önce yayınlanır; Info masa sırasını taşımaya devam eder.
            GameEvents.RaiseCustomerLeftAngry(Info);

            if (Table != null)
            {
                Table.Release();
            }
        }

        private void HideOverlays()
        {
            if (orderBubble != null)
            {
                orderBubble.Hide();
            }

            if (patienceBar != null)
            {
                patienceBar.Hide();
            }
        }

        /// <summary>Hedefe doğru yürür; varınca konumu hedefe sabitler ve true döner.</summary>
        private bool MoveTowards(Vector3 target)
        {
            target.z = transform.position.z;
            transform.position = Vector3.MoveTowards(transform.position, target, settings.walkSpeed * Time.deltaTime);

            if ((transform.position - target).sqrMagnitude <= settings.seatReachDistance * settings.seatReachDistance)
            {
                transform.position = target;
                return true;
            }

            return false;
        }

        // --- Görünüm ---

        /// <summary>Müşterinin yüz ifadesi; otururken sabır barının rengiyle aynı eşiklerle değişir.</summary>
        private enum Mood
        {
            None = 0,
            Normal = 1,
            Happy = 2,
            Impatient = 3,
            Angry = 4,
            Sad = 5
        }

        private Mood mood = Mood.None;

        /// <summary>Müşteriye karakter görseli verildi mi? (Tüm tipler için ortak; CustomerTypeData.sprite'tan önce gelir.)</summary>
        private bool HasMoodArt => look != null;

        // Derinlik sırası: otururken/yerken masasının y adımında sandalyeyle masa arasında; yürürken ayak y'sine göre.
        // Oturan müşterinin ayağı masanın ön kenarına denk gelir; masanın sırası kullanılır ki oturunca sıçrama olmasın.
        private void ApplySortOrder()
        {
            if (body == null)
            {
                return;
            }

            bool atTable = State == CustomerState.Seated || State == CustomerState.Eating || State == CustomerState.WaitingWithoutCake;
            if (atTable && Table != null)
            {
                body.sortingOrder = Table.DepthOrder(SalonSortOrder.DepthCustomerSeated);
                return;
            }

            float footY = transform.position.y + (settings != null ? settings.customerVisualBottomY : 0f);
            body.sortingOrder = SalonSortOrder.Depth(footY, SalonSortOrder.CustomerWalkingLayer(Id));
        }

        // İki kareli yürüme: yalnızca gövde görseli değişir, müşterinin konumu ve yürüme süresi değişmez.
        // Yürüme kareleri yoksa büst görseli kalır. Sabrı bitip giderken üzgün kareler (varsa) kullanılır.
        private void UpdateWalk()
        {
            if (body == null || !HasMoodArt)
            {
                return;
            }

            bool sad = (State == CustomerState.LeavingAngry || State == CustomerState.LeavingWithoutCake || IsDoorPatienceRed) &&
                       look.HasSadWalk;
            if (!sad && !look.HasWalk)
            {
                return;
            }

            bool firstFrame = (int)(walkTime * settings.walkFramesPerSecond) % 2 == 0;
            walkTime += Time.deltaTime;
            Sprite frame = sad
                ? (firstFrame ? look.sadWalk1 : look.sadWalk2)
                : (firstFrame ? look.walk1 : look.walk2);
            if (body.sprite != frame)
            {
                DrawBody(frame);
            }
        }

        // Yürüme karesinden büste döner (oturunca).
        private void StopWalk()
        {
            walkTime = 0f;
            mood = Mood.None;
            SetMood(Mood.Normal);
        }

        // Tüm ifadeler ve yürüme kareleri normal görselin ölçeğiyle çizilir; taban hizalı olduğu için ayaklar yerinde kalır.
        private void DrawBody(Sprite sprite)
        {
            SpriteFitter.GetOrAdd(body).Set(sprite, Color.white, true, look.normal);

            // Boyu farklı görselde gövdenin konumu değişir; sallanma yeni konumdan hesaplanır.
            bodyBasePosition = body.transform.localPosition;
        }

        private void ApplyAppearance()
        {
            if (body == null)
            {
                return;
            }

            look = settings != null ? settings.GetRandomCustomerLook() : null;
            if (HasMoodArt)
            {
                ApplyArtLayout();
                mood = Mood.None;
                SetMood(Mood.Normal);
                return;
            }

            if (Type == null)
            {
                return;
            }

            if (Type.sprite != null)
            {
                body.sprite = Type.sprite;
                body.color = Color.white;
            }
            else
            {
                body.color = Type.placeholderColor;
            }
        }

        /// <summary>
        /// Görselli müşteri yerleşimi (SalonSettings): görsel masa ve sandalyeyle aynı tuvalde olduğu için oturunca
        /// onlarla hizalanır; sabır barı ve balon başın üstüne taşınır.
        /// </summary>
        private void ApplyArtLayout()
        {
            Vector2 size = settings.customerVisualSize;
            SpriteFitter.GetOrAdd(body).Configure(size, new Vector2(0f, settings.customerVisualBottomY + size.y * 0.5f), FitAlignment.Bottom);

            SetPatienceBarOffset(settings.customerPatienceBarOffsetY);

            if (orderBubble != null)
            {
                orderBubble.transform.localPosition = new Vector3(0f, settings.customerBubbleOffsetY, 0f);
            }
        }

        // Görselli müşteride sabır barının yüksekliği (kapıda ayakta / masada oturan baş). Yer tutucu müşteride prefab'taki yer kalır.
        private void SetPatienceBarOffset(float offsetY)
        {
            if (patienceBar != null && HasMoodArt)
            {
                patienceBar.transform.localPosition = new Vector3(0f, offsetY, 0f);
            }
        }

        /// <summary>Otururken sabır oranına göre ifade: yeşil normal, sarı sabırsız, kırmızı kızgın.</summary>
        private void UpdateMoodFromPatience()
        {
            if (!HasMoodArt)
            {
                return;
            }

            float ratio = PatienceRatio;
            if (ratio <= settings.patienceRedThreshold)
            {
                SetMood(Mood.Angry);
            }
            else if (ratio <= settings.patienceYellowThreshold)
            {
                SetMood(Mood.Impatient);
            }
            else
            {
                SetMood(Mood.Normal);
            }
        }

        private void SetMood(Mood newMood)
        {
            if (!HasMoodArt || body == null || newMood == mood)
            {
                return;
            }

            mood = newMood;
            Sprite sprite = null;
            switch (newMood)
            {
                case Mood.Happy: sprite = look.happy; break;
                case Mood.Impatient: sprite = look.impatient; break;
                case Mood.Angry: sprite = look.angry; break;
                case Mood.Sad: sprite = look.sad != null ? look.sad : look.impatient; break;
            }

            if (sprite == null)
            {
                sprite = look.normal;
            }

            DrawBody(sprite);
        }
    }
}
