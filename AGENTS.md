# Unity Project Guidelines

## 1. General Rules

- 사용자와의 의사소통은 한국어로 한다.
- 작업 전 기존 프로젝트 구조와 관련 코드를 파악한다.
- 사용자가 요청하지 않은 기능을 임의로 추가하지 않는다.
- 기존 기능과 코드 스타일을 최대한 유지한다.
- 불필요한 리팩토링을 하지 않는다.
- 단순하게 해결할 수 있는 문제를 과도하게 추상화하지 않는다.
- 요구사항이 불명확하고 구현에 중대한 영향을 미치는 경우 사용자에게 질문한다.
- 임시 해결책보다 문제의 근본적인 원인을 해결한다.

## 2. Coding Conventions

- 클래스, 구조체, 열거형, 메서드, 프로퍼티는 PascalCase를 사용한다.
- 지역 변수와 매개변수는 camelCase를 사용한다.
- private 필드는 _camelCase를 사용한다.
- 변수와 메서드의 이름은 역할을 명확하게 나타내도록 작성한다.
- 불필요한 public 접근 제한자 사용을 지양한다.
- Inspector에 노출할 필드는 private과 [SerializeField]를 사용한다.
- 매직 넘버 사용을 지양한다.
- 주석은 코드의 동작 자체보다 구현 의도와 이유를 설명한다.
- 기존 프로젝트에 별도의 코딩 컨벤션이 있다면 이를 우선한다.

## 3. Architecture

- Unity의 컴포넌트 기반 설계를 활용한다.
- 각 클래스는 가능한 한 하나의 명확한 책임을 갖도록 한다.
- 상속보다 컴포지션을 우선적으로 고려한다.
- 클래스 간 불필요한 의존성을 줄인다.
- Singleton 패턴을 남용하지 않는다.
- 이벤트 기반 구조는 필요한 경우에만 사용한다.
- 설정값이나 공유 데이터에는 필요에 따라 ScriptableObject를 활용한다.
- 불필요한 Manager 클래스, 인터페이스, 추상 클래스를 생성하지 않는다.

## 4. Unity Lifecycle

- Awake는 내부 참조 및 초기 상태 설정에 사용한다.
- Start는 초기화 이후 필요한 작업에 사용한다.
- OnEnable과 OnDisable에서 필요한 이벤트를 구독 및 해제한다.
- Update는 프레임마다 실행해야 하는 작업에만 사용한다.
- FixedUpdate는 물리 관련 갱신에 사용한다.
- LateUpdate는 카메라 추적 등 다른 갱신 이후 실행할 작업에 사용한다.
- 서로 다른 GameObject의 실행 순서를 임의로 가정하지 않는다.
- 프레임 속도에 독립적인 처리가 필요한 경우 적절한 deltaTime을 사용한다.

## 5. Performance

- Update 내부에서 불필요한 메모리 할당을 피한다.
- 반복적으로 사용하는 컴포넌트 참조는 캐싱한다.
- Find 계열 메서드를 반복적으로 호출하지 않는다.
- 빈번하게 호출되는 코드에서 불필요한 LINQ 사용을 지양한다.
- 반복적으로 생성 및 제거되는 오브젝트에는 Object Pooling을 고려한다.
- 불필요한 Update 메서드를 작성하지 않는다.
- 근거 없는 조기 최적화를 지양한다.
- 성능 문제가 발생하면 Profiler를 통한 검증을 우선한다.

## 6. Inspector and Serialization

- Inspector에서 수정할 필요가 있는 값은 [SerializeField]로 노출한다.
- 필요한 경우 [Header], [Tooltip], [Range], [Min]을 사용한다.
- 필수 컴포넌트에는 필요에 따라 [RequireComponent]를 사용한다.
- 기존 직렬화 필드의 이름이나 타입을 함부로 변경하지 않는다.
- 직렬화 필드의 이름 변경이 필요한 경우 [FormerlySerializedAs] 사용을 고려한다.
- 기존 Inspector 참조와 설정값을 보존한다.

## 7. File and Asset Management

- 기존 프로젝트의 폴더 구조를 유지한다.
- MonoBehaviour 및 ScriptableObject 클래스의 이름과 파일명을 일치시킨다.
- .meta 파일과 GUID를 임의로 변경하거나 삭제하지 않는다.
- 에셋을 이동할 때는 해당 .meta 파일도 함께 이동한다.
- Scene, Prefab, Animator 등의 직렬화 파일을 불필요하게 직접 수정하지 않는다.
- Library, Temp, Logs, obj 등 자동 생성 디렉터리를 수정하지 않는다.
- ProjectSettings와 Packages 설정을 사용자 요청 없이 변경하지 않는다.
- 기존 에셋을 삭제하기 전에 참조 관계를 확인한다.

## 8. Compatibility

- ProjectSettings/ProjectVersion.txt를 통해 Unity 버전을 확인한다.
- 현재 Unity 버전에서 지원하는 API를 사용한다.
- Deprecated API 사용을 지양한다.
- 기존 Input System과 Render Pipeline을 유지한다.
- 외부 패키지나 라이브러리를 임의로 설치하지 않는다.
- 특정 플랫폼에 종속되는 기능은 프로젝트의 빌드 대상과 호환성을 확인한다.

## 9. Git

- 작업 전 기존 변경 사항을 확인한다.
- 사용자가 작성한 변경 사항을 임의로 되돌리지 않는다.
- 사용자 요청 없이 commit, push, merge를 실행하지 않는다.
- reset --hard, clean -fd, force push 등 파괴적인 명령을 임의로 실행하지 않는다.
- 작업 범위와 무관한 파일을 수정하지 않는다.

## 10. Verification

- 수정 이후 컴파일 오류 발생 가능성을 확인한다.
- 기존 기능에 미치는 영향을 검토한다.
- 실행 가능한 테스트가 있다면 적절하게 수행한다.
- 실제로 실행하지 않은 테스트를 성공했다고 보고하지 않는다.
- Unity Editor에서 직접 확인해야 하는 사항은 별도로 명시한다.

## 11. Task Completion

작업 완료 후 다음 내용을 간결하게 보고한다.

- 구현 및 수정한 내용
- 변경된 주요 파일
- Unity Editor에서 추가로 설정해야 하는 사항
- 테스트 및 검증 결과
- 확인하지 못한 사항과 잠재적인 문제점

## 12. GameObject and Component Management

- GameObject, UI, Camera, Light 등 사전에 배치할 수 있는 오브젝트를 스크립트로 생성하지 않는다.
- `new GameObject()` 및 `AddComponent()`를 이용한 불필요한 런타임 구성을 금지한다.
- GameObject 생성 및 컴포넌트 추가는 Unity Editor에서 직접 수행하는 것을 원칙으로 한다.
- 적, 투사체, 이펙트 등 런타임 생성이 필요한 오브젝트는 미리 제작된 Prefab을 Instantiate하여 사용한다.
- UI의 위치, 크기, 색상, 레이아웃 등은 가능한 한 Inspector에서 설정한다.
- 오브젝트 간 참조는 가능한 한 [SerializeField]를 통해 Inspector에서 연결한다.
- Editor에서 수행해야 하는 작업은 Hierarchy 구조, 컴포넌트, Inspector 설정값을 구체적으로 안내한다.
- 오브젝트나 Scene을 자동으로 구성하는 임시 Editor 스크립트를 생성하지 않는다.

## 13. Folder and File Structure

- 새로운 폴더를 임의로 생성하지 않는다.
- 기존 프로젝트의 폴더 구조를 그대로 사용한다.
- 스크립트는 기본적으로 Assets/Scripts에 배치한다.
- 기능별, 역할별 분류를 위한 하위 폴더를 임의로 생성하지 않는다.
- Core, Managers, Systems, Utilities, Services 등의 폴더를 불필요하게 생성하지 않는다.
- 에셋은 기존에 존재하는 해당 유형의 폴더에 배치한다.
- 필요한 폴더가 존재하지 않는다면 사용자에게 먼저 확인한다.
- 기존 파일을 임의로 이동하거나 폴더 구조를 재편성하지 않는다.

## 14. Build and Execution

- 사용자의 프롬프트에 빌드를 수행하라는 명시적인 요청이 없는 경우 빌드하지 않는다.
- 코드 수정, 기능 구현, 오류 수정 등의 요청을 빌드 요청으로 간주하지 않는다.
- 검증을 목적으로 임의로 빌드하지 않는다.
- Unity CLI 및 Batch Mode를 이용한 빌드도 동일한 규칙을 적용한다.
- 사용자의 요청 없이 Build Settings, Build Profiles 및 Player Settings를 변경하지 않는다.
- 빌드 대상 플랫폼을 임의로 변경하지 않는다.
- 기존 빌드 결과물을 임의로 수정하거나 삭제하지 않는다.
- 빌드가 필요하다고 판단되는 경우 그 이유를 설명하고 사용자에게 먼저 허락을 구한다.
- 빌드를 수행하지 않았다면 빌드 성공 여부를 단정하지 않는다.

## 15. Image and Sprite Generation

- 이미지 및 스프라이트 생성 작업 전 Aseprite MCP 사용 가능 여부를 확인한다.
- Aseprite MCP가 연결되어 있다면 이미지 생성 및 편집에 우선적으로 활용한다.
- Aseprite MCP를 사용할 수 없다면 임의로 설치하지 않고 사용자에게 알린다.
- 기존 프로젝트의 아트 스타일, 해상도, 색상 팔레트 및 픽셀 크기를 유지한다.
- 픽셀 아트에 불필요한 안티앨리어싱이나 보간을 적용하지 않는다.
- 스프라이트를 생성하기 위해 런타임 이미지 생성 스크립트를 작성하지 않는다.
- 애니메이션 스프라이트는 프레임 크기와 정렬 기준을 일관되게 유지한다.
- 편집용 원본 파일(.ase, .aseprite)과 Unity에서 사용하는 이미지 파일(.png)을 분리하여 관리한다.
- 편집용 원본 파일은 Assets 외부의 Aseprite 폴더에 저장한다.
- 내보낸 PNG 파일은 Assets/Sprites 또는 기존 이미지 폴더에 저장한다.
- Aseprite 원본 파일을 삭제하지 않고 보존한다.
- 기존 이미지 및 원본 파일을 사용자 허락 없이 덮어쓰거나 삭제하지 않는다.
- 이미지 생성 이후 필요한 Sprite Mode, Pixels Per Unit, Filter Mode 등의 Import Settings를 안내한다.